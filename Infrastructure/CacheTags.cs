namespace Site.Infrastructure;

// The webhook evicts `<type>` and `<type>:<id>`, so every cached page is tagged with these names. It evicts `*`, which
// every cached page carries, when a delivery names more types than it evicts one by one.
public static class CacheTags
{
    public const string AllPages = "*";

    public static string TypeTag(string type) => type;

    public static string EntryTag(string type, Guid id) => $"{type}:{id:D}";
}
