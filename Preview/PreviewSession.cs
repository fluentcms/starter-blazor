using System.Buffers.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Site.Infrastructure;

namespace Site.Preview;

// What the preview link names and the cookie keeps: the token as the host issued it, the entry and the locale.
public sealed partial record PreviewSession(string Token, Guid Id, string Locale)
{
    public const string CookieName = "fluentcms_preview";

    private const int MinimumTokenLength = 16;
    private const int CookieLimit = 4096;

    // The token is written as it is; the value is never put in HTML, and no character of a token needs escaping in JSON.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // A browser drops a cookie whose name and value pass 4096 bytes. The value is base64url (4 characters per 3 bytes,
    // which the cookie's URI encoding keeps as they are) of the session's JSON.
    private static readonly int LongestToken =
        (CookieLimit - CookieName.Length - 1) * 3 / 4
        - JsonSerializer.Serialize(new CookieValue("", Guid.Empty.ToString("D"), ""), Json).Length
        - Locales.All.Max(locale => locale.Length);

    public string Address(string? slug) => IsSlug(slug) ? slug : Id.ToString("D");

    public static PreviewSession? Parse(string? token, string? id, string? locale)
    {
        if (token is null || token.Length < MinimumTokenLength || token.Length > LongestToken || !TokenShape().IsMatch(token))
        {
            return null;
        }

        if (!Guid.TryParseExact(id, "D", out var entry) || !Locales.IsLocale(locale))
        {
            return null;
        }

        return new PreviewSession(token, entry, locale!);
    }

    // One path segment of the article route: no separator, escape, dot segment, space or control character.
    public static bool IsSlug([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] string? value) =>
        value is { Length: > 0 and <= 200 } and not "." and not ".." && !NotInSlug().IsMatch(value);

    public string ToCookie() =>
        Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(new CookieValue(Token, Id.ToString("D"), Locale), Json));

    public static PreviewSession? FromCookie(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        try
        {
            var read = JsonSerializer.Deserialize<CookieValue>(Base64Url.DecodeFromChars(value), Json);
            return read is null ? null : Parse(read.Token, read.Id, read.Locale);
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            return null;
        }
    }

    // What is left of the token's life, from its `exp`. The host has just accepted the token, so it is read unchecked.
    public TimeSpan Lifetime(DateTimeOffset now)
    {
        var parts = Token.Split('.');
        if (parts.Length == 3)
        {
            try
            {
                using var payload = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[1]));
                if (payload.RootElement.ValueKind == JsonValueKind.Object
                    && payload.RootElement.TryGetProperty("exp", out var exp)
                    && exp.ValueKind == JsonValueKind.Number)
                {
                    var left = Math.Floor(exp.GetDouble() - now.ToUnixTimeSeconds());
                    return TimeSpan.FromSeconds(Math.Clamp(left, 1, TimeSpan.FromHours(24).TotalSeconds));
                }
            }
            catch (Exception exception) when (exception is FormatException or JsonException)
            {
            }
        }

        return TimeSpan.FromMinutes(10);
    }

    private sealed record CookieValue(string? Token, string? Id, string? Locale);

    // \z, not $, which also matches before a final line feed.
    [GeneratedRegex(@"\A[A-Za-z0-9._~+/=-]+\z")]
    private static partial Regex TokenShape();

    [GeneratedRegex(@"[/\\%?#\s\u0000-\u001f\u007f]")]
    private static partial Regex NotInSlug();
}
