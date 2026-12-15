namespace Site.Articles;

public static class ArticlePaths
{
    public static string List(string locale, int page = 1) =>
        page > 1 ? $"/{locale}/articles/page/{page}" : $"/{locale}/articles";

    public static string Article(string locale, string slug) => $"/{locale}/articles/{Uri.EscapeDataString(slug)}";
}
