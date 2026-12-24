using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Site.Tests;

// The site in Production, on a stub of the host: no FluentCMS runs. A setting given here takes the place of the default one.
internal sealed class SiteFactory(params (string Key, string Value)[] settings) : WebApplicationFactory<Program>
{
    public const string Secret = "test-signing-secret";

    public string Environment { get; init; } = "Production";

    public StubHost Host { get; } = new();

    public ConcurrentQueue<Stored> Cache { get; } = [];

    public LogRecorder Log { get; } = new();

    public HttpClient Browser() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    public static async Task<HttpResponseMessage> DeliverAsync(
        HttpClient client, string body, string secret = Secret, DateTimeOffset? at = null)
    {
        var time = (at ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        var signature = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{time}.{body}"));
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/revalidate");
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        request.Headers.Add("X-FluentCMS-Signature", $"t={time},v1={Convert.ToHexStringLower(signature)}");
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environment);
        builder.UseSetting("FluentCms:Url", "https://cms.example.test");
        builder.UseSetting("FluentCms:Key", "test-key");
        builder.UseSetting("FluentCms:WebhookSecret", Secret);
        builder.UseSetting("FluentCms:Rendering:Origin", "https://site.example.test");
        builder.UseSetting("FluentCms:Rendering:Locales:2", "fr-CA");

        // A build that is not published has a fallback for static files, which takes GET of any path and makes a POST a 405.
        builder.UseSetting("DisableStaticAssetNotFoundRuntimeFallback", "true");
        foreach (var (key, value) in settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureLogging(logging => logging.ClearProviders().AddProvider(Log));
        builder.ConfigureTestServices(services =>
        {
            services.ConfigureHttpClientDefaults(http => http.ConfigurePrimaryHttpMessageHandler(() => Host));

            var store = services.Last(service => service.ServiceType == typeof(IOutputCacheStore));
            services.AddSingleton<IOutputCacheStore>(provider => new RecordingStore((IOutputCacheStore)store.ImplementationFactory!(provider), Cache));
        });
    }

    internal sealed record Stored(string[] Tags, TimeSpan Lifetime);

    private sealed class RecordingStore(IOutputCacheStore inner, ConcurrentQueue<Stored> stored) : IOutputCacheStore
    {
        public ValueTask EvictByTagAsync(string tag, CancellationToken cancellationToken) => inner.EvictByTagAsync(tag, cancellationToken);

        public ValueTask<byte[]?> GetAsync(string key, CancellationToken cancellationToken) => inner.GetAsync(key, cancellationToken);

        public ValueTask SetAsync(string key, byte[] value, string[]? tags, TimeSpan validFor, CancellationToken cancellationToken)
        {
            stored.Enqueue(new Stored(tags ?? [], validFor));
            return inner.SetAsync(key, value, tags, validFor, cancellationToken);
        }
    }
}

internal sealed class LogRecorder : ILoggerProvider
{
    public ConcurrentQueue<(string Category, LogLevel Level, string Message)> Lines { get; } = [];

    public ILogger CreateLogger(string categoryName) => new Recorder(categoryName, Lines);

    public void Dispose()
    {
    }

    private sealed class Recorder(string category, ConcurrentQueue<(string, LogLevel, string)> lines) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            lines.Enqueue((category, logLevel, formatter(state, exception)));
    }
}

// One article, `hello` in every locale, with an image and a link to itself in its body.
internal sealed class StubHost : HttpMessageHandler
{
    public static readonly Guid ArticleId = new("0193a0c2-5f4e-7c1d-9a3b-2b8f6e1d4c70");

    public static readonly Guid ImageId = new("0193a0c2-5f4e-7c1d-9a3b-2b8f6e1d4c71");

    public bool Down { get; set; }

    public bool MediaDown { get; set; }

    public bool LinksDown { get; set; }

    public string Alt { get; set; } = "A harbour";

    public ConcurrentQueue<string> Reads { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        var query = Uri.UnescapeDataString(request.RequestUri.Query);
        Reads.Enqueue(path + query);
        return Task.FromResult(Answer(path, query));
    }

    // Disposed with each HttpClient handler chain, and used by the next one.
    protected override void Dispose(bool disposing)
    {
    }

    private HttpResponseMessage Answer(string path, string query)
    {
        const string Delivery = "/api/delivery/v1/";
        var linked = query.Contains("filter[id]", StringComparison.Ordinal);
        if (Down || (MediaDown && path.StartsWith($"{Delivery}media/", StringComparison.Ordinal)) || (LinksDown && linked))
        {
            return Json(HttpStatusCode.ServiceUnavailable, "{}");
        }

        var locale = query.Split('?', '&').FirstOrDefault(part => part.StartsWith("locale=", StringComparison.Ordinal))?["locale=".Length..] ?? "en";
        return path switch
        {
            $"{Delivery}article" => Json(HttpStatusCode.OK, $$"""{ "items": [{{Article(locale)}}] }"""),
            $"{Delivery}article/by/slug/hello" => Json(HttpStatusCode.OK, Article(locale)),
            _ when path == $"{Delivery}article/{ArticleId}" => Json(HttpStatusCode.OK, Article(locale)),
            _ when path == $"{Delivery}media/{ImageId}" => Json(HttpStatusCode.OK, $$"""
                { "id": "{{ImageId}}", "mimeType": "image/png", "width": 640, "height": 480, "isPrivate": false, "alt": "{{Alt}}", "urls": { "original": "/media/{{ImageId}}/original/harbour.png" } }
                """),
            _ => Json(HttpStatusCode.NotFound, """{ "status": 404, "code": "FCMS2001", "title": "Not found" }"""),
        };
    }

    private static string Article(string locale) => $$"""
        {
          "id": "{{ArticleId}}", "locale": "{{locale}}", "title": "Hello", "slug": "hello",
          "body": { "type": "doc", "content": [
            { "type": "paragraph", "content": [{ "type": "text", "text": "Again", "marks": [{ "type": "entryLink", "attrs": { "entryType": "article", "entryId": "{{ArticleId}}" } }] }] },
            { "type": "media", "attrs": { "mediaId": "{{ImageId}}" } }
          ] }
        }
        """;

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, status == HttpStatusCode.OK ? "application/json" : "application/problem+json") };
}
