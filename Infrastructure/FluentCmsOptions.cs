namespace Site.Infrastructure;

public sealed class FluentCmsOptions
{
    public const string Section = "FluentCms";

    public string? Url { get; set; }

    public string? Key { get; set; }

    public string? WebhookSecret { get; set; }

    public string? AdminOrigin { get; set; }
}
