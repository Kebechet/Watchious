using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// A text and the value that belongs to it, at the two ends of a row: "Distance" and "5.2 km".
public sealed class LabeledContent : View
{
    [Parameter]
    public string? Text { get; set; }

    [Parameter]
    public string? Value { get; set; }

    // Controls side by side, instead of Value.
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(LabeledContent));
        builder.AddAttribute(1, nameof(Text), Text);
        builder.AddAttribute(2, nameof(Value), ChildContent is null ? Value : null);
        AddViewAttributes(builder);
        AddTextColor(builder);
        builder.AddContent(ContentSequence, ChildContent);
        builder.CloseElement();
    }
}
