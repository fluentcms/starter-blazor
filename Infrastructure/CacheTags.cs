namespace Site.Infrastructure;

// The webhook evicts `<type>` and `<type>:<id>`, so every cached page is tagged with these names.
public static class CacheTags
{
    public static string TypeTag(string type) => type;

    public static string EntryTag(string type, Guid id) => $"{type}:{id:D}";
}
