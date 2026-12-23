using FluentCMS.Rendering;

namespace Site.Articles;

public static class ArticlePaths
{
    public static string List(string locale, int page = 1) =>
        page > 1 ? $"/{locale}/articles/page/{page}" : $"/{locale}/articles";

    public static string Article(string locale, string slug) => $"/{locale}/articles/{Uri.EscapeDataString(slug)}";

    // The route of the type for FluentCMS.Rendering. Only a draft can come without a slug, and it is previewed at its id.
    public static string Of(RouteEntry entry) =>
        Article(entry.Locale, entry["slug"] is { Length: > 0 } slug ? slug : entry.Id.ToString("D"));
}
