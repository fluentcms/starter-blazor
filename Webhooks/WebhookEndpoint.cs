using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Text.Unicode;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.Options;
using Site.Infrastructure;

namespace Site.Webhooks;

// The target of a FluentCMS webhook: it evicts the cached pages that a published change touches. Evicting a tag twice
// does no harm, so no delivery id is stored.
public static partial class WebhookEndpoint
{
    private const int MaxBodyBytes = 1024 * 1024;
    private const int MaxCacheTypes = 100;
    private const int MaxEventLength = 64;
    private const string Path = "/api/revalidate";

    public static IEndpointConventionBuilder MapWebhook(this IEndpointRouteBuilder app)
    {
        if (!string.IsNullOrEmpty(app.ServiceProvider.GetRequiredService<IOptions<FluentCmsOptions>>().Value.WebhookSecret))
        {
            return app.MapPost(Path, HandleAsync).DisableAntiforgery();
        }

        app.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(WebhookEndpoint))
            .LogInformation("FluentCms:WebhookSecret is not set, so {Path} answers 404.", Path);

        // Mapped all the same, so that the host's delivery log shows the reason and not a page.
        return app.MapPost(Path, () => Error(StatusCodes.Status404NotFound, "Webhook not configured.")).DisableAntiforgery();
    }

    private static async Task<IResult> HandleAsync(
        HttpRequest request, IOptions<FluentCmsOptions> options, IOutputCacheStore cache, ILoggerFactory loggers)
    {
        var logger = loggers.CreateLogger(typeof(WebhookEndpoint));

        // Logged only when shaped like the host's ids, so a forged header cannot write into the log.
        var delivery = !request.Headers.TryGetValue("X-FluentCMS-Delivery", out var deliveryHeader) ? "none"
            : DeliveryPattern().IsMatch(deliveryHeader.ToString()) ? deliveryHeader.ToString()
            : "invalid";

        var signatureHeader = request.Headers["X-FluentCMS-Signature"];
        var signature = WebhookSignature.Parse(signatureHeader.Count == 1 ? signatureHeader[0] : null);
        if (signature is null)
        {
            return Refuse(logger, delivery, "malformed");
        }

        if (!WebhookSignature.IsFresh(signature, DateTimeOffset.UtcNow.ToUnixTimeSeconds()))
        {
            return Refuse(logger, delivery, "stale");
        }

        byte[]? body;
        try
        {
            body = await ReadBodyAsync(request, request.HttpContext.RequestAborted);
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException)
        {
            // A client that went away mid-body; nobody may be left to read the answer.
            logger.LogWarning("Webhook delivery {Delivery} refused: body could not be read.", delivery);
            return Error(StatusCodes.Status400BadRequest, "Body could not be read.");
        }

        if (body is null)
        {
            return Error(StatusCodes.Status413PayloadTooLarge, "Body too large.");
        }

        if (!WebhookSignature.Matches(signature, body, options.Value.WebhookSecret!))
        {
            return Refuse(logger, delivery, "mismatch");
        }

        // The signature covers the body and not the X-FluentCMS-Event header, so the event is read from the body.
        if (ParsePayload(body) is not { } payload)
        {
            return Error(StatusCodes.Status400BadRequest, "Body is not a webhook payload.");
        }

        if (payload.Event == "ping")
        {
            return Results.Json(new { ok = true });
        }

        // The content events that change what is published; the others, such as content.draft_saved, are ignored below.
        if (payload.Event is "content.published" or "content.unpublished" or "content.trashed" or "content.restored" or "content.purged")
        {
            if (payload.Type is not { } type || !TypePattern().IsMatch(type)
                || payload.DocumentId is not { } documentId || !IdPattern().IsMatch(documentId))
            {
                return Error(StatusCodes.Status400BadRequest, "Content event without a valid type and documentId.");
            }

            return await EvictAsync(cache, [CacheTags.TypeTag(type), CacheTags.EntryTag(type, Guid.Parse(documentId))]);
        }

        // The media events that change what a page shows; an upload or a move to another folder does not. Pages are not tagged
        // with their images, so every page goes. The sitemap has none.
        if (payload.Event is "media.updated" or "media.replaced" or "media.deleted")
        {
            return await EvictAsync(cache, [CacheTags.AllPages]);
        }

        if (payload.Event == "cache.invalidated")
        {
            if (payload.Tags is null && payload.Types is null)
            {
                return Error(StatusCodes.Status400BadRequest, "cache.invalidated without tags or types.");
            }

            // Since 1.1.0 data.types names every type for a site's tag, which names none; a 1.0.0 host sends tags only.
            string[] types = [.. (payload.Tags ?? [])
                .Select(tag => HostTypeTag().Match(tag))
                .Where(match => match.Success)
                .Select(match => match.Groups[1].Value)
                .Concat(payload.Types ?? [])
                .Where(type => TypePattern().IsMatch(type))
                .Select(CacheTags.TypeTag)
                .Distinct()
                .Take(MaxCacheTypes + 1)];

            // Past the limit one tag on every page evicts them all, so that no type is left stale. The sitemap has its own.
            if (types.Length > MaxCacheTypes)
            {
                return await EvictAsync(cache, [CacheTags.AllPages, CacheTags.Sitemap]);
            }

            return await EvictAsync(cache, (payload.Tags ?? []).Any(IsMediaTag) ? [CacheTags.AllPages, .. types] : types);
        }

        return Results.Json(new { ignored = payload.Event[..Math.Min(payload.Event.Length, MaxEventLength)] });
    }

    // The host's `media:<id>` of an asset and `media-presets:<site id>` of the sizes its images are served in.
    private static bool IsMediaTag(string tag) =>
        tag.StartsWith("media:", StringComparison.Ordinal) || tag.StartsWith("media-presets:", StringComparison.Ordinal);

    private static IResult Error(int status, string error) => Results.Json(new { error }, statusCode: status);

    private static IResult Refuse(ILogger logger, string delivery, string reason)
    {
        logger.LogWarning("Webhook delivery {Delivery} refused: signature {Reason}.", delivery, reason);
        return Error(StatusCodes.Status401Unauthorized, "Invalid signature.");
    }

    // Null for a body over the limit. The bytes are counted as they arrive: a chunked body has no Content-Length.
    private static async Task<byte[]?> ReadBodyAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (request.ContentLength > MaxBodyBytes)
        {
            return null;
        }

        using var body = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int read;
        while ((read = await request.Body.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (body.Length + read > MaxBodyBytes)
            {
                return null;
            }

            body.Write(buffer, 0, read);
        }

        return body.ToArray();
    }

    // Null unless the body is a UTF-8 JSON object with a string `event`.
    private static Payload? ParsePayload(byte[] body)
    {
        ReadOnlyMemory<byte> json = body;
        if (json.Span.StartsWith(Encoding.UTF8.Preamble))
        {
            json = json[Encoding.UTF8.Preamble.Length..];
        }

        // JsonDocument does not check the encoding of a string until the string is read.
        if (!Utf8.IsValid(json.Span))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (Text(root, "event") is not { } name)
            {
                return null;
            }

            var data = Property(root, "data");
            return new Payload(
                name, Text(data, "type"), Text(data, "documentId"), Texts(data, "tags"), Texts(data, "types"));
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            // InvalidOperationException: a \u escape of half a surrogate pair, in a name or a string that is read.
            return null;
        }
    }

    private static JsonElement Property(JsonElement node, string name) =>
        node.ValueKind == JsonValueKind.Object && node.TryGetProperty(name, out var value) ? value : default;

    private static string? Text(JsonElement node, string name) =>
        Property(node, name) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;

    // Null unless an array; the items that are not strings are left out.
    private static string[]? Texts(JsonElement node, string name) =>
        Property(node, name) is { ValueKind: JsonValueKind.Array } values
            ? [.. values.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!)]
            : null;

    private static async Task<IResult> EvictAsync(IOutputCacheStore cache, string[] tags)
    {
        foreach (var tag in tags)
        {
            // Not cancelled with the request: a host that stops waiting must not leave some of the tags cached.
            await cache.EvictByTagAsync(tag, CancellationToken.None);
        }

        return Results.Json(new { revalidated = tags });
    }

    [GeneratedRegex(@"^[A-Za-z0-9-]{1,64}\z")]
    private static partial Regex DeliveryPattern();

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9_-]{0,99}\z")]
    private static partial Regex TypePattern();

    [GeneratedRegex(@"^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\z")]
    private static partial Regex IdPattern();

    // The host's type tag is `type:<site id or "global">:<type>`; its `entry:<id>` and `site:<id>` tags name no type.
    [GeneratedRegex(@"^type:[^:]{1,64}:([^:]+)\z")]
    private static partial Regex HostTypeTag();

    private sealed record Payload(
        string Event, string? Type, string? DocumentId, IReadOnlyList<string>? Tags, IReadOnlyList<string>? Types);
}
