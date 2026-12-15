namespace Site.Preview;

// The response headers of the preview, set first in the pipeline and as the response starts, so that they are on every
// answer: an error page, a static asset, and a page replayed from the output cache with the current configuration's
// value rather than the one stored with it.
public sealed class PreviewHeaders(AdminOrigin adminOrigin, ILogger<PreviewHeaders> logger) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        if (adminOrigin.IsMisconfigured)
        {
            logger.LogWarning(
                "FluentCms:AdminOrigin is not an origin, so the admin cannot frame the site or speak to the preview. "
                + "Expected https://host[:port]: lowercase, no default port, no path, an IDN host in punycode.");
        }

        app.Use((context, nextMiddleware) =>
        {
            // Read before the request runs: the exception handler and the status-code pages change the path.
            var sensitive = context.Request.Path.StartsWithSegments(PreviewEndpoints.Path) || PreviewCookie.IsPresent(context.Request);
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers.ContentSecurityPolicy = adminOrigin.FrameAncestors;
                if (sensitive)
                {
                    headers["Referrer-Policy"] = "no-referrer";
                    if (string.IsNullOrEmpty(headers.CacheControl))
                    {
                        headers.CacheControl = "no-store";
                    }
                }

                return Task.CompletedTask;
            });
            return nextMiddleware(context);
        });
        next(app);
    };
}
