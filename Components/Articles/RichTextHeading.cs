using System.Text.Json;
using FluentCMS.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Site.Components.Articles;

// A heading of rich text, between h2 and h6: the title of the page is the only h1.
public sealed class RichTextHeading : ComponentBase
{
    [Parameter, EditorRequired]
    public RichTextNode Node { get; set; } = default!;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        var level = Node.Attributes.TryGetProperty("level", out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)
            ? Math.Clamp(number, 2, 6)
            : 2;
        builder.OpenElement(0, $"h{level}");
        builder.AddAttribute(1, "class", level switch { 2 => "text-2xl font-semibold", 3 => "text-xl font-semibold", _ => "text-lg font-semibold" });
        builder.AddContent(2, Node.Children);
        builder.CloseElement();
    }
}
