using System.Text.Json;
using FluentCMS.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.Options;
using Site.Articles;
using Site.Cms;

namespace Site.Components.Articles;

// The article as structured data for search engines (https://schema.org/Article). FluentCMS.Rendering does not write it.
public sealed class ArticleJsonLd : ComponentBase
{
    [Inject]
    private IOptions<RenderingOptions> Rendering { get; set; } = default!;

    [Parameter, EditorRequired]
    public Article Article { get; set; } = default!;

    [Parameter, EditorRequired]
    public string Locale { get; set; } = "";

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        var data = new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "Article",
            ["headline"] = Article.Title,
            ["description"] = Article.Seo?.MetaDescription,
            ["inLanguage"] = Locale,
            ["url"] = Address(ArticlePaths.Article(Locale, Article)),
            ["image"] = Image(),
            ["datePublished"] = Article.PublishedOn ?? Article.PublishedAt,
            ["dateModified"] = Article.UpdatedAt,
            ["author"] = Author(),
        };

        // As markup, since a script element does not decode HTML. The serializer writes <, > and & as \u escapes, so no text
        // of the content can close the element.
        builder.AddMarkupContent(0, $"<script type=\"application/ld+json\">{JsonSerializer.Serialize(Present(data))}</script>");
    }

    private Dictionary<string, object?>? Author() => Article.Author?.Entry is not { Name: { } name } author ? null : Present(new()
    {
        ["@type"] = "Person",
        ["name"] = name,
        ["url"] = Address(string.IsNullOrEmpty(author.Slug) ? null : ArticlePaths.Author(Locale, author.Slug)),
    });

    // The widest of the image's sizes, below MediaUrl when the host gives a relative address.
    private string? Image()
    {
        var urls = ImageAsset.From(Article.Hero)?.Urls;
        return (urls?.Sources?.MaxBy(source => source.Width)?.Url ?? urls?.Original) is { Length: > 0 } url
            && Uri.TryCreate(new Uri(Rendering.Value.MediaUrl!.TrimEnd('/') + "/"), url.StartsWith("//", StringComparison.Ordinal) ? url : url.TrimStart('/'), out var address)
                ? address.AbsoluteUri
                : null;
    }

    private string? Address(string? path) => path is null ? null : new Uri(Rendering.Value.Origin + path).AbsoluteUri;

    private static Dictionary<string, object?> Present(Dictionary<string, object?> data) =>
        data.Where(pair => pair.Value is not null).ToDictionary();
}
