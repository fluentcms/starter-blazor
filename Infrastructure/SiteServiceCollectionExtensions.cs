namespace Site.Infrastructure;

public static class SiteServiceCollectionExtensions
{
    public static IServiceCollection AddSiteOptions(this IServiceCollection services)
    {
        services.AddOptions<SiteOptions>()
            .BindConfiguration(SiteOptions.Section)
            .Validate(
                options => TimeZoneInfo.TryFindSystemTimeZoneById(options.TimeZone, out var zone) && zone.HasIanaId,
                $"The setting {SiteOptions.Section}:{nameof(SiteOptions.TimeZone)} is not a time zone: set it to an IANA name, such as Europe/Paris or UTC.")
            .Validate(
                options => options.PageReadsPerMinute >= 0,
                $"The setting {SiteOptions.Section}:{nameof(SiteOptions.PageReadsPerMinute)} is negative: set it to a number of requests, or to 0 for no limit.")
            .ValidateOnStart();
        return services;
    }
}
