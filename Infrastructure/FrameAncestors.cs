using FluentCMS.Rendering;
using Microsoft.Extensions.Options;

namespace Site.Infrastructure;

// Only the admin may frame the site, or the site itself when no admin is set. FluentCMS.Rendering sends this header on the
// answers of a preview only, and the admin also frames the published page. It is set first in the pipeline and as the
// answer starts, so that it is on every answer: an error page, a static asset and a page replayed from the output cache.
public static class FrameAncestors
{
    public static IServiceCollection AddFrameAncestors(this IServiceCollection services) =>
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
                    context.Response.Headers.ContentSecurityPolicy = policy;
                    return Task.CompletedTask;
                });
                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
