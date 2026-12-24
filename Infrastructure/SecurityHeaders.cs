using FluentCMS.Rendering;
using Microsoft.Extensions.Options;

namespace Site.Infrastructure;

// Only the admin may frame the site, or the site itself when no admin is set. FluentCMS.Rendering sends frame-ancestors on
// the answers of a preview only, and the admin also frames the published page. The headers are set first in the pipeline
// and as the answer starts, so that they are on every answer: an error page, a static asset and a page replayed from the
// output cache.
public static class SecurityHeaders
{
    public static IServiceCollection AddSecurityHeaders(this IServiceCollection services) =>
        services.AddTransient<IStartupFilter, Filter>();

    private sealed class Filter(IOptions<RenderingOptions> options) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            var policy = $"frame-ancestors {options.Value.Preview.AdminOrigin ?? "'self'"}";
            app.Use((context, nextMiddleware) =>
            {
                context.Response.OnStarting(() =>
                {
                    var headers = context.Response.Headers;
                    headers.ContentSecurityPolicy = policy;
                    headers.XContentTypeOptions = "nosniff";

                    // An answer of a preview has the stricter no-referrer, from FluentCMS.Rendering.
                    headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
                    return Task.CompletedTask;
                });
                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
