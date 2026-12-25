using Microsoft.AspNetCore.OutputCaching;

namespace Site.Infrastructure;

// The output cache of the pages, in one place. A page opts in with [OutputCache(PolicyName = PageCache.Policy)]; it carries
// CacheTags.AllPages, and the tags of what it reads are added during the request by ArticleReader. FluentCMS.Rendering
// keeps a request with a preview cookie out of the cache. A cached page must not use [StreamRendering]: a streamed page
// answers 200 for a page not found and sets an antiforgery cookie, so it is never stored.
public static class PageCache
{
    public const string Policy = "Pages";

    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);

    // Of a page that shows without a part that the host may still give.
    public static readonly TimeSpan IncompleteLifetime = TimeSpan.FromMinutes(1);

    private const string EnhancedNavigationHeader = "blazor-enhanced-nav";

    public static IServiceCollection AddPageCache(this IServiceCollection services) =>
        services.AddOutputCache(options =>
        {
            // The key is the path as requested, so that a slug in another case is its own entry.
            options.UseCaseSensitivePaths = true;

            // Only a 200 without a cookie is stored (the default policy). The key holds nothing a visitor varies freely:
            // neither the query string nor the Host header.
            options.AddPolicy(Policy, policy => policy
                .Expire(Lifetime)
                .SetVaryByQuery([])
                .SetVaryByHost(false)
                .Tag(CacheTags.AllPages));
        });

    // After the routing that WebApplication adds first, so that the output cache sees the policy of the page's endpoint.
    public static IApplicationBuilder UsePageCache(this IApplicationBuilder app)
    {
        // The output cache stores header values through a case-insensitive table of common strings, so a replayed response
        // carries blazor-enhanced-nav as "Allow"; blazor.web.js compares it with "allow" and falls back to a full page
        // load. The value is put back before the response starts.
        app.Use((context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                if (string.Equals(headers[EnhancedNavigationHeader], "allow", StringComparison.OrdinalIgnoreCase))
                {
                    headers[EnhancedNavigationHeader] = "allow";
                }

                return Task.CompletedTask;
            });
            return next(context);
        });

        // The method is part of the key, so a HEAD would read the host for an entry of its own. Below this point it is a GET,
        // whose body the server leaves out, and it is put back for what runs after it. A HEAD ignores a Range, which a GET of
        // a static file does not.
        app.Use(async (context, next) =>
        {
            var request = context.Request;
            if (!HttpMethods.IsHead(request.Method) || request.Headers.Range.Count > 0)
            {
                await next(context);
                return;
            }

            request.Method = HttpMethods.Get;
            try
            {
                await next(context);
            }
            finally
            {
                request.Method = HttpMethods.Head;
            }
        });
        return app.UseOutputCache();
    }

    public static void AddTags(HttpContext? context, params ReadOnlySpan<string> tags)
    {
        if (context?.Features.Get<IOutputCacheFeature>()?.Context is not { } cache)
        {
            return;
        }

        foreach (var tag in tags)
        {
            cache.Tags.Add(tag);
        }
    }

    public static void ShortenLifetime(HttpContext? context)
    {
        if (context?.Features.Get<IOutputCacheFeature>()?.Context is { } cache)
        {
            cache.ResponseExpirationTimeSpan = IncompleteLifetime;
        }
    }
}
