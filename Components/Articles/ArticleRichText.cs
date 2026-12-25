using FluentCMS.Rendering;

namespace Site.Components.Articles;

// How CmsRichText writes the body of an article and the bio of an author. The class names are here since Tailwind reads them from Components/ only.
public static class ArticleRichText
{
    public static void Configure(RichTextOptions options)
    {
        options.Block<CalloutSection>("callout");
        options.Node<RichTextHeading>("heading");
        options.Node<RichTextImage>("media");

        // A link to an entry with no page on the site, such as one that is not published, has no href, and then looks like the text around it.
        options.Classes["a"] = "[&[href]]:text-blue-700 [&[href]]:underline";
        options.Classes["blockquote"] = "space-y-4 border-l-4 border-gray-300 pl-4 italic";
        options.Classes["code"] = "rounded bg-gray-100 px-1 font-mono text-[0.9em]";
        options.Classes["hr"] = "border-gray-300";
        options.Classes["ol"] = "list-decimal space-y-1 pl-6";
        options.Classes["pre"] = "overflow-x-auto rounded bg-gray-100 p-4 font-mono text-sm";
        options.Classes["ul"] = "list-disc space-y-1 pl-6";
    }
}
