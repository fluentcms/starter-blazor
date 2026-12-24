using System.Globalization;
using FluentCMS.Rendering;
using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.Extensions.Options;
using Site.Components.Pages;

namespace Site.Articles;

// The route of a page also matches another letter case and a slash at the end, and each form would read the host and get a
// cache entry of its own. They redirect to the path that ArticlePaths builds, so this runs before the output cache.
public static class CanonicalPaths
{
    public static IApplicationBuilder UseCanonicalPaths(this IApplicationBuilder app) => app.Use((context, next) =>
    {
        var request = context.Request;
        if ((HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
            && Of(context) is { } path
            && PathString.FromUriComponent(path).Value != request.Path.Value)
        {
            // Relative, so neither the Host header nor the scheme behind a proxy is in it.
            context.Response.Redirect(path + request.QueryString.ToUriComponent(), permanent: true);
            return Task.CompletedTask;
        }

        return next(context);
    });

    // Null for another endpoint, and for a locale or a page number that no page has.
    private static string? Of(HttpContext context)
    {
        var page = context.GetEndpoint()?.Metadata.GetMetadata<ComponentTypeMetadata>()?.Type;
        var values = context.Request.RouteValues;
        var locale = context.RequestServices.GetRequiredService<IOptions<RenderingOptions>>().Value.Locales
            .FirstOrDefault(locale => string.Equals(locale, values["Locale"] as string, StringComparison.OrdinalIgnoreCase));
        if (locale is null)
        {
            return null;
        }

        // A slug of FluentCMS has no upper case letter.
        if (page == typeof(ArticlePage) && values["Slug"] is string slug)
        {
            return ArticlePaths.Article(locale, slug.ToLowerInvariant());
        }

        if (page != typeof(ArticleListPage))
        {
            return null;
        }

        return values["Page"] is not string number ? ArticlePaths.List(locale)
            : int.Parse(number, CultureInfo.InvariantCulture) is > 1 and var shown ? ArticlePaths.List(locale, shown)
            : null;
    }
}
