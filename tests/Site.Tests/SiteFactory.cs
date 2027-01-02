using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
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

    // The address that a request comes from, which the test server does not set.
    public const string AddressHeader = "Test-Address";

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
        builder.UseSetting("FluentCms:Rendering:Webhook:Secret", Secret);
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
            services.AddTransient<IStartupFilter, AddressFilter>();
            services.ConfigureHttpClientDefaults(http => http.ConfigurePrimaryHttpMessageHandler(() => Host));

            var store = services.Last(service => service.ServiceType == typeof(IOutputCacheStore));
            services.AddSingleton<IOutputCacheStore>(provider => new RecordingStore((IOutputCacheStore)store.ImplementationFactory!(provider), Cache));
        });
    }

    private sealed class AddressFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress = IPAddress.TryParse(context.Request.Headers[AddressHeader], out var address) ? address : null;
                return nextMiddleware(context);
            });
            next(app);
        };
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

// One article, `hello` in every locale, with an image and a link to itself in its body, of the author `ada` and with the
// tag `dotnet`.
internal sealed class StubHost : HttpMessageHandler
{
    // The site of the CMS that every preview token is of.
    public const string TokenSite = "my-site";

    public static readonly Guid ArticleId = new("0193a0c2-5f4e-7c1d-9a3b-2b8f6e1d4c70");

    public static readonly Guid ImageId = new("0193a0c2-5f4e-7c1d-9a3b-2b8f6e1d4c71");

    public static readonly Guid AuthorId = new("0193a0c2-5f4e-7c1d-9a3b-2b8f6e1d4c73");

    public static readonly Guid TagId = new("0193a0c2-5f4e-7c1d-9a3b-2b8f6e1d4c74");

    private static readonly string Tag = $$"""{ "id": "{{TagId}}", "type": "tag", "locale": "", "name": "dotnet", "slug": "dotnet" }""";

    public bool Down { get; set; }

    public bool MediaDown { get; set; }

    public bool LinksDown { get; set; }

    public string Alt { get; set; } = "A harbour";

    public string Title { get; set; } = "Hello";

    public string VideoUrl { get; set; } = "https://video.example.test/watch?v=1&t=2";

    // The locale whose article has no slug of its own, so that the host answers the one of another locale.
    public string? WithoutSlug { get; set; }

    // The list has one more page than the one asked for.
    public bool HasNext { get; set; }

    public bool NoArticles { get; set; }

    public ConcurrentQueue<string> Reads { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        var query = Uri.UnescapeDataString(request.RequestUri.Query);
        Reads.Enqueue(path + query);
        if (request.Headers.Authorization?.Scheme == "Preview"
            && request.Headers.TryGetValues("X-Cms-Site", out var sites) && sites.Single() != TokenSite)
        {
            return Task.FromResult(Json(HttpStatusCode.Forbidden, """{ "status": 403, "code": "FCMS3121", "title": "Outside the site" }"""));
        }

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
            $"{Delivery}article" => Json(
                HttpStatusCode.OK, $$"""{ "items": [{{(NoArticles ? "" : Article(locale))}}], "nextCursor": {{(HasNext ? "\"next\"" : "null")}} }"""),
            $"{Delivery}author" => Json(HttpStatusCode.OK, $$"""{ "items": [{{Author}}] }"""),
            $"{Delivery}author/by/slug/ada" => Json(HttpStatusCode.OK, Author),
            $"{Delivery}tag" => Json(HttpStatusCode.OK, $$"""{ "items": [{{Tag}}] }"""),
            $"{Delivery}tag/by/slug/dotnet" => Json(HttpStatusCode.OK, Tag),
            $"{Delivery}article/by/slug/hello" => Json(HttpStatusCode.OK, Article(locale)),
            _ when path == $"{Delivery}article/{ArticleId}" => Json(HttpStatusCode.OK, Article(locale)),
            _ when path == $"{Delivery}media/{ImageId}" => Json(HttpStatusCode.OK, Image),
            _ => Json(HttpStatusCode.NotFound, """{ "status": 404, "code": "FCMS2001", "title": "Not found" }"""),
        };
    }

    private string Image => $$"""
        {
          "id": "{{ImageId}}", "type": "media", "mimeType": "image/png", "width": 640, "height": 480, "isPrivate": false, "alt": "{{Alt}}",
          "urls": { "original": "/media/{{ImageId}}/original/harbour.png" }
        }
        """;

    private string Author => $$"""
        {
          "id": "{{AuthorId}}", "type": "author", "locale": "", "name": "Ada", "slug": "ada", "avatar": {{Image}},
          "bio": { "type": "doc", "content": [{ "type": "paragraph", "content": [{ "type": "text", "text": "Writes about harbours." }] }] }
        }
        """;

    private string Article(string locale) => $$"""
        {
          "id": "{{ArticleId}}", "locale": "{{locale}}", "title": {{JsonSerializer.Serialize(Title)}}, "slug": "hello",
          "fallbacks": {{(locale == WithoutSlug ? """{ "slug": "en" }""" : "null")}},
          "author": {{Author}}, "tags": [{{Tag}}], "hero": {{Image}},
          "category": "news", "publishedOn": "2026-12-01T23:30:00-05:00", "updatedAt": "2026-12-03T10:00:00Z",
          "videoUrl": {{JsonSerializer.Serialize(VideoUrl)}},
          "body": { "type": "doc", "content": [
            { "type": "paragraph", "content": [{ "type": "text", "text": "Again", "marks": [{ "type": "entryLink", "attrs": { "entryType": "article", "entryId": "{{ArticleId}}" } }] }] },
            { "type": "media", "attrs": { "mediaId": "{{ImageId}}" } }
          ] }
        }
        """;

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, status == HttpStatusCode.OK ? "application/json" : "application/problem+json") };
}
