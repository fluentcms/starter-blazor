using FluentCMS.Client;

namespace Site.Articles;

// The first page of the list of articles as an entry that is the same in every locale: CmsHead links the locales of a page
// only for an entry with a route. No type of the host has this name.
[ContentType(TypeName)]
public sealed class ArticleListEntry : Entry
{
    public const string TypeName = "article-list";

    public ArticleListEntry() => Locale = "";
}
