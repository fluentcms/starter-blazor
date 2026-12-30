namespace Site.Infrastructure;

// The webhook of FluentCMS.Rendering evicts `<type>` and `entry:<id>`, so every cached page is tagged with these names. The
// package adds a tag of its own to every cached answer, and evicts it for a change of a media file or of the whole site.
public static class CacheTags
{
    public static string TypeTag(string type) => type;

    public static string EntryTag(Guid id) => $"entry:{id:D}";
}
