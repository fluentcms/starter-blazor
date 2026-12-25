using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using FluentCMS.Rendering;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Site.Components;

namespace Site.Infrastructure;

// A page that is not in the output cache reads the host, and an unknown slug is never in it. The limit counts these
// requests for each address of a visitor. It runs after the output cache, so a page answered from there does not count. A
// page opts in with [EnableRateLimiting(PageRateLimit.Policy)].
public static class PageRateLimit
{
    public const string Policy = "Pages";

    public static IServiceCollection AddPageRateLimit(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = RefuseAsync;
            options.AddPolicy(Policy, context =>
            {
                var limit = context.RequestServices.GetRequiredService<IOptions<SiteOptions>>().Value.PageReadsPerMinute;
                var visitor = VisitorOf(context.Connection.RemoteIpAddress);
                return limit == 0
                    ? RateLimitPartition.GetNoLimiter(visitor)
                    : RateLimitPartition.GetFixedWindowLimiter(
                        visitor, _ => new FixedWindowRateLimiterOptions { PermitLimit = limit, Window = TimeSpan.FromMinutes(1) });
            });
        });

    // With a body, so that the page not found is not shown for this status.
    private static async ValueTask RefuseAsync(OnRejectedContext rejected, CancellationToken cancellationToken)
    {
        var context = rejected.HttpContext;
        if (rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var wait))
        {
            context.Response.Headers.RetryAfter = Math.Ceiling(wait.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        }

        var site = context.RequestServices.GetRequiredService<IOptions<RenderingOptions>>().Value;
        context.Response.ContentType = "text/plain; charset=utf-8";
        await context.Response.WriteAsync(SiteTexts.Of(PageLocale.Of(context), site).TooManyRequests, cancellationToken);
    }

    // An IPv6 visitor has a whole /64 of addresses to choose from, so those count as one.
    private static string VisitorOf(IPAddress? address) => address switch
    {
        null => "",
        { IsIPv4MappedToIPv6: true } => address.MapToIPv4().ToString(),
        { AddressFamily: AddressFamily.InterNetworkV6 } => Convert.ToHexString(address.GetAddressBytes().AsSpan(0, 8)),
        _ => address.ToString(),
    };
}
