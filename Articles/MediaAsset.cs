using FluentCMS.Client;

namespace Site.Articles;

// An asset as the Delivery API's media route answers it, for the media nodes of rich text, which hold only its id.
public sealed class MediaAsset : Entry
{
    public string? Alt { get; set; }

    public int? Width { get; set; }

    public int? Height { get; set; }

    public MediaUrls? Urls { get; set; }
}
