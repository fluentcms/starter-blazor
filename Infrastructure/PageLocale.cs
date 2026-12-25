using FluentCMS.Rendering;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Extensions.Options;

namespace Site.Infrastructure;

// The locale in the path that the visitor asked for, also while the page not found or the error page is shown in its place;
// the default one for a path without a locale of the site.
public static class PageLocale
{
    public static string Of(HttpContext context)
    {
        var path = context.Features.Get<IExceptionHandlerPathFeature>()?.Path
            ?? context.Features.Get<IStatusCodeReExecuteFeature>()?.OriginalPath
            ?? context.Request.Path.Value;
        var first = path?.Split('/').ElementAtOrDefault(1);
        var locales = context.RequestServices.GetRequiredService<IOptions<RenderingOptions>>().Value.Locales;
        return locales.FirstOrDefault(locale => string.Equals(locale, first, StringComparison.OrdinalIgnoreCase)) ?? locales[0];
    }
}
