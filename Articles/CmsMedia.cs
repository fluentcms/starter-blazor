using FluentCMS.Client;
using Microsoft.Extensions.Options;
using Site.Infrastructure;

namespace Site.Articles;

// Images load in the visitor's browser from the host's origin. A private asset has no URL, so it gives no image.
public sealed class CmsMedia(IOptions<FluentCmsOptions> options)
{
    public CmsImage? ToImage(MediaReference? media) => Create(media?.Urls?.Original, media?.Alt, media?.Width, media?.Height);

    public CmsImage? ToImage(MediaAsset? asset) => Create(asset?.Urls?.Original, asset?.Alt, asset?.Width, asset?.Height);

    private CmsImage? Create(string? url, string? alt, int? width, int? height)
    {
        if (string.IsNullOrEmpty(url))
        {
            return null;
        }

        // The URL is below the host's base address, as the API's routes are, so a base with a path keeps it.
        var baseUrl = options.Value.Url!.TrimEnd('/') + "/";
        var src = new Uri(new Uri(baseUrl), url.TrimStart('/'));
        return new CmsImage(src.AbsoluteUri, alt ?? "", width ?? 1200, height ?? 675);
    }
}
