using System.Globalization;
using FluentCMS.Rendering;
using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.Extensions.Options;
using Site.Components.Pages;

namespace Site.Articles;

// The route of a page also matches another letter case and a slash at the end, and each form would read the host and get a
// cache entry of its own. They redirect to the path that ArticlePaths builds, so this runs before the output cache. The
// same goes for the sitemap.
public static class CanonicalPaths
{
    public static IApplicationBuilder UseCanonicalPaths(this IApplicationBuilder app) => app.Use((context, next) =>
    {
        var request = context.Request;
        if ((HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
            && (OfPage(context) ?? OfSitemap(context)) is { } path
            && PathString.FromUriComponent(path).Value != request.Path.Value)
        {
            // Relative, so neither the Host header nor the scheme behind a proxy is in it.
            context.Response.Redirect(path + request.QueryString.ToUriComponent(), permanent: true);
            return Task.CompletedTask;
        }

        return next(context);
    });

    // Null for another endpoint, and for a locale or a page number that no page has.
    private static string? OfPage(HttpContext context)
    {
        var values = context.Request.RouteValues;
        var locale = context.RequestServices.GetRequiredService<IOptions<RenderingOptions>>().Value.Locales
            .FirstOrDefault(locale => string.Equals(locale, values["Locale"] as string, StringComparison.OrdinalIgnoreCase));
        var number = values["Page"] is string text ? int.Parse(text, CultureInfo.InvariantCulture) : (int?)null;
        if (locale is null || number < 2)
        {
            return null;
        }

        // A slug of FluentCMS has no upper case letter.
        var slug = (values["Slug"] as string)?.ToLowerInvariant() ?? "";
        var page = context.GetEndpoint()?.Metadata.GetMetadata<ComponentTypeMetadata>()?.Type;
        return page == typeof(ArticlePage) ? ArticlePaths.Article(locale, slug)
            : page == typeof(ArticleListPage) ? ArticlePaths.List(locale, number ?? 1)
            : page == typeof(TagPage) ? ArticlePaths.Tag(locale, slug, number ?? 1)
            : page == typeof(AuthorPage) ? ArticlePaths.Author(locale, slug, number ?? 1)
            : null;
    }

    // The routes of FluentCMS.Rendering.
    private static string? OfSitemap(HttpContext context) => (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText switch
    {
        "/sitemap.xml" => "/sitemap.xml",
        "/sitemap-{file:int}.xml" => $"/sitemap-{int.Parse((string)context.Request.RouteValues["file"]!, CultureInfo.InvariantCulture)}.xml",
        _ => null,
    };
}
