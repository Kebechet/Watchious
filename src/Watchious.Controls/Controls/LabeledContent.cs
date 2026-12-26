using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>A text and the value that belongs to it, at the two ends of a row: "Distance" and "5.2 km".</summary>
public sealed class LabeledContent : View
{
    /// <summary>What the value is, such as "Distance".</summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>The value, such as "5.2 km".</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>Controls side by side, instead of Value.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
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
