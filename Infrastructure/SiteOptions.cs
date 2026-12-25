namespace Site.Infrastructure;

public sealed class SiteOptions
{
    public const string Section = "Site";

    public string TimeZone { get; set; } = "UTC";

    public int PageReadsPerMinute { get; set; } = 120;
}
