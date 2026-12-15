using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Site.Webhooks;

public sealed record WebhookSignatureHeader(string Timestamp, IReadOnlyList<byte[]> Signatures);

// `t=<unix seconds>,v1=<hex>[,v1=<hex>]`: one `t`, one `v1` per signing secret, nothing else.
public static partial class WebhookSignature
{
    public const int ToleranceSeconds = 300;

    private const int MaxHeaderLength = 1024;
    private const int MaxParts = 8;

    public static WebhookSignatureHeader? Parse(string? header)
    {
        if (header is null || header.Length > MaxHeaderLength)
        {
            return null;
        }

        var parts = header.Split(',');
        if (parts.Length > MaxParts)
        {
            return null;
        }

        string? timestamp = null;
        List<byte[]> signatures = [];
        foreach (var part in parts)
        {
            var separator = part.IndexOf('=');
            if (separator < 0)
            {
                return null;
            }

            var key = part[..separator];
            var value = part[(separator + 1)..];
            if (key == "t" && timestamp is null && TimestampPattern().IsMatch(value))
            {
                timestamp = value;
            }
            else if (key == "v1" && SignaturePattern().IsMatch(value))
            {
                signatures.Add(Convert.FromHexString(value));
            }
            else
            {
                return null;
            }
        }

        return timestamp is not null && signatures.Count > 0 ? new WebhookSignatureHeader(timestamp, signatures) : null;
    }

    public static bool IsFresh(WebhookSignatureHeader header, long nowSeconds) =>
        Math.Abs(nowSeconds - long.Parse(header.Timestamp, CultureInfo.InvariantCulture)) <= ToleranceSeconds;

    // The HMAC covers the body's bytes as they arrived, so no decoding can change what is checked.
    public static bool Matches(WebhookSignatureHeader header, ReadOnlySpan<byte> body, string secret)
    {
        using var hmac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(secret));
        hmac.AppendData(Encoding.ASCII.GetBytes($"{header.Timestamp}."));
        hmac.AppendData(body);
        var expected = hmac.GetHashAndReset();

        // Every `v1` is compared, so the time taken does not tell which one matched.
        var matched = false;
        foreach (var candidate in header.Signatures)
        {
            matched |= CryptographicOperations.FixedTimeEquals(candidate, expected);
        }

        return matched;
    }

    // `\z`, since `$` also matches before a final line feed.
    [GeneratedRegex(@"^[0-9]{1,12}\z")]
    private static partial Regex TimestampPattern();

    [GeneratedRegex(@"^[0-9a-fA-F]{64}\z")]
    private static partial Regex SignaturePattern();
}
