using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Site.Articles;

namespace Site.Components.Articles;

// Renders rich text from its nodes. Every string of the host goes through the renderer, which encodes it; no HTML of
// the host reaches the page as markup. A node of a type this code does not know renders its children.
public sealed class RichText : ComponentBase
{
    [Parameter]
    public JsonElement? Value { get; set; }

    [Parameter]
    public IReadOnlyDictionary<Guid, CmsImage>? Images { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (Value is not { ValueKind: JsonValueKind.Object } document)
        {
            return;
        }

        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "class", "space-y-4 leading-7");
        RenderNodes(builder, document, inline: false);
        builder.CloseElement();
    }

    private void RenderNodes(RenderTreeBuilder builder, JsonElement parent, bool inline)
    {
        if (!parent.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var node in content.EnumerateArray())
        {
            if (node.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            JsonElement[] marks = node.TryGetProperty("marks", out var list) && list.ValueKind == JsonValueKind.Array
                ? [.. list.EnumerateArray().Where(mark => mark.ValueKind == JsonValueKind.Object)]
                : [];
            builder.OpenRegion(0);
            RenderMarked(builder, node, marks, 0, inline);
            builder.CloseRegion();
        }
    }

    // The first mark is the outermost element, as in the Next.js starter.
    private void RenderMarked(RenderTreeBuilder builder, JsonElement node, JsonElement[] marks, int index, bool inline)
    {
        if (index == marks.Length)
        {
            RenderNode(builder, node, inline);
            return;
        }

        var mark = marks[index];
        var attrs = Attrs(mark);
        var element = Text(mark, "type") switch
        {
            "bold" => "strong",
            "italic" => "em",
            "underline" => "u",
            "strike" => "s",
            "code" => "code",
            "link" when SafeHref(Text(attrs, "href")) is not null => "a",

            // An entry link holds an id and no URL, so only its text shows.
            _ => null,
        };
        if (element is null)
        {
            RenderMarked(builder, node, marks, index + 1, inline);
            return;
        }

        builder.OpenRegion(1);
        builder.OpenElement(0, element);
        if (element == "code")
        {
            builder.AddAttribute(1, "class", "rounded bg-gray-100 px-1 font-mono text-[0.9em]");
        }
        else if (element == "a")
        {
            var newTab = Text(attrs, "target") == "_blank";
            builder.AddAttribute(2, "href", SafeHref(Text(attrs, "href")));
            builder.AddAttribute(3, "title", Text(attrs, "title"));
            builder.AddAttribute(4, "target", newTab ? "_blank" : null);
            builder.AddAttribute(5, "rel", newTab ? "noopener noreferrer" : null);
            builder.AddAttribute(6, "class", "text-blue-700 underline");
        }

        RenderMarked(builder, node, marks, index + 1, inline);
        builder.CloseElement();
        builder.CloseRegion();
    }

    private void RenderNode(RenderTreeBuilder builder, JsonElement node, bool inline)
    {
        var attrs = Attrs(node);
        switch (Text(node, "type"))
        {
            case "text":
                builder.AddContent(0, Text(node, "text"));
                break;
            case "paragraph":
                Element(builder, "p", null, node, inline: true);
                break;
            case "heading":
                // The title of the page is the only h1.
                var level = Math.Clamp(Number(attrs, "level") ?? 2, 2, 6);
                var size = level switch { 2 => "text-2xl font-semibold", 3 => "text-xl font-semibold", _ => "text-lg font-semibold" };
                Element(builder, $"h{level}", size, node, inline: true);
                break;
            case "bulletList":
                Element(builder, "ul", "list-disc space-y-1 pl-6", node, inline: false);
                break;
            case "orderedList":
                builder.OpenElement(1, "ol");
                builder.AddAttribute(2, "start", Number(attrs, "start"));
                builder.AddAttribute(3, "class", "list-decimal space-y-1 pl-6");
                RenderNodes(builder, node, inline: false);
                builder.CloseElement();
                break;
            case "listItem":
                Element(builder, "li", null, node, inline: false);
                break;
            case "blockquote":
                Element(builder, "blockquote", "space-y-4 border-l-4 border-gray-300 pl-4 italic", node, inline: false);
                break;
            case "codeBlock":
                builder.OpenElement(4, "pre");
                builder.AddAttribute(5, "class", "overflow-x-auto rounded bg-gray-100 p-4 font-mono text-sm");
                Element(builder, "code", null, node, inline: true);
                builder.CloseElement();
                break;
            case "horizontalRule":
                builder.OpenElement(6, "hr");
                builder.AddAttribute(7, "class", "border-gray-300");
                builder.CloseElement();
                break;
            case "hardBreak":
                builder.OpenElement(8, "br");
                builder.CloseElement();
                break;
            case "media":
                RenderMedia(builder, attrs, inline);
                break;
            case "inlineBlock":
                RenderInlineBlock(builder, attrs, inline);
                break;
            default:
                RenderNodes(builder, node, inline);
                break;
        }
    }

    private void Element(RenderTreeBuilder builder, string name, string? cssClass, JsonElement node, bool inline)
    {
        builder.OpenElement(10, name);
        builder.AddAttribute(11, "class", cssClass);
        RenderNodes(builder, node, inline);
        builder.CloseElement();
    }

    // A media node whose asset was not read, such as a private one, shows nothing.
    private void RenderMedia(RenderTreeBuilder builder, JsonElement attrs, bool inline)
    {
        if (!Guid.TryParse(Text(attrs, "mediaId"), out var id) || Images?.GetValueOrDefault(id) is not { } image)
        {
            return;
        }

        if (!inline)
        {
            builder.OpenElement(20, "figure");
        }

        builder.OpenComponent<CmsImg>(21);
        builder.AddComponentParameter(22, nameof(CmsImg.Image), image);
        builder.AddComponentParameter(23, nameof(CmsImg.Alt), Text(attrs, "alt"));
        builder.AddComponentParameter(24, nameof(CmsImg.Title), Text(attrs, "title"));
        builder.AddComponentParameter(25, nameof(CmsImg.Class), inline ? "inline h-auto max-w-full" : "h-auto w-full rounded");
        builder.CloseComponent();

        if (!inline)
        {
            builder.CloseElement();
        }
    }

    // The body takes one inline block, the callout.
    private static void RenderInlineBlock(RenderTreeBuilder builder, JsonElement attrs, bool inline)
    {
        if (Text(attrs, "blockType") != "callout"
            || !attrs.TryGetProperty("data", out var data)
            || Text(data, "text") is not { Length: > 0 } callout)
        {
            return;
        }

        builder.OpenElement(30, inline ? "span" : "aside");
        builder.AddAttribute(31, "class", "block whitespace-pre-line rounded border-l-4 border-amber-400 bg-amber-50 p-4");
        builder.AddContent(32, callout);
        builder.CloseElement();
    }

    // http, https, mailto, tel and site-relative only. Browsers drop control characters and read "\" as "/", so both are refused.
    private static string? SafeHref(string? value)
    {
        if (value is null || value.Any(c => char.IsControl(c) || c == '\\'))
        {
            return null;
        }

        var href = value.Trim();
        if (href.StartsWith('/'))
        {
            return href.StartsWith("//", StringComparison.Ordinal) ? null : href;
        }

        return href.StartsWith("http:", StringComparison.OrdinalIgnoreCase)
            || href.StartsWith("https:", StringComparison.OrdinalIgnoreCase)
            || href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)
            || href.StartsWith("tel:", StringComparison.OrdinalIgnoreCase)
            ? href
            : null;
    }

    private static JsonElement Attrs(JsonElement element) =>
        element.TryGetProperty("attrs", out var attrs) && attrs.ValueKind == JsonValueKind.Object ? attrs : default;

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static int? Number(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)
            ? number
            : null;
}
