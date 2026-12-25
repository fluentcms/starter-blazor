using FluentCMS.Rendering;
using Site.Cms;

namespace Site.Articles;

public static class ArticlePaths
{
    public static string List(string locale, int page = 1) => Numbered($"/{locale}/articles", page);

    public static string Tag(string locale, string slug, int page = 1) => Numbered($"/{locale}/tags/{Uri.EscapeDataString(slug)}", page);

    public static string Author(string locale, string slug, int page = 1) => Numbered($"/{locale}/authors/{Uri.EscapeDataString(slug)}", page);

    public static string Article(string locale, string slug) => $"/{locale}/articles/{Uri.EscapeDataString(slug)}";

    // Null for an article without a slug of its own in the locale. The host answers the slug of another locale for it, at
    // which the article has no page in this one.
    public static string? Article(string locale, Article article) =>
        string.IsNullOrEmpty(article.Slug) || article.Fallbacks?.Slug is not null ? null : Article(locale, article.Slug);

    // The route of the type for FluentCMS.Rendering. Only a draft can come without a slug, and it is previewed at its id.
    public static string Of(RouteEntry entry) =>
        Article(entry.Locale, entry["slug"] is { Length: > 0 } slug ? slug : entry.Id.ToString("D"));

    private static string Numbered(string path, int page) => page > 1 ? $"{path}/page/{page}" : path;
}
