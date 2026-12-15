using Microsoft.Extensions.Options;
using Site.Infrastructure;

namespace Site.Preview;

// The origin of the FluentCMS admin, which frames the preview and speaks to it, read from the current configuration on
// every use. A value that is not exactly an origin counts as unset, so that it never reaches a header malformed.
public sealed class AdminOrigin(IOptionsMonitor<FluentCmsOptions> options)
{
    public string? Current => Parse(options.CurrentValue.AdminOrigin);

    public string FrameAncestors => $"frame-ancestors {Current ?? "'self'"}";

    public bool IsMisconfigured => !string.IsNullOrWhiteSpace(options.CurrentValue.AdminOrigin) && Current is null;

    // The value must equal the origin a browser serializes: lowercase, no default port, no path, an IDN host in punycode.
    public static string? Parse(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.EndsWith('/'))
        {
            trimmed = trimmed[..^1];
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return null;
        }

        var host = uri.HostNameType == UriHostNameType.Dns ? uri.IdnHost : uri.Host;
        var origin = uri.IsDefaultPort ? $"{uri.Scheme}://{host}" : $"{uri.Scheme}://{host}:{uri.Port}";
        return string.Equals(origin, trimmed, StringComparison.Ordinal) ? origin : null;
    }
}
