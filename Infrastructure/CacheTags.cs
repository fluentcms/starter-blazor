namespace Site.Infrastructure;

// The webhook evicts `<type>` and `<type>:<id>`, so every cached page is tagged with these names. It evicts `*`, which
// every cached page carries, when a delivery names more types than it evicts one by one. The sitemap of
// FluentCMS.Rendering is tagged with its types and with `sitemap`, and not with `*`.
public static class CacheTags
{
    public const string AllPages = "*";

    public const string Sitemap = "sitemap";

    public static string TypeTag(string type) => type;

    public static string EntryTag(string type, Guid id) => $"{type}:{id:D}";
}
