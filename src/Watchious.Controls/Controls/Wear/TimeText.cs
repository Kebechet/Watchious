using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Watchious.Controls;

namespace Wear;

/// <summary>The clock along the top of a round Wear OS screen.</summary>
/// <remarks>
/// Every Watchious screen shows it; a TimeText anywhere in a page puts its Text before the time while that page is shown. Wear
/// OS only: watchOS keeps its clock in the corner.
/// </remarks>
public sealed class TimeText : ComponentBase
{
    /// <summary>A text before the time.</summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>Whether the time is there.</summary>
    [Parameter]
    public bool IsVisible { get; set; } = true;

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "Wear.TimeText");
        builder.AddAttribute(1, nameof(Text), Text);
        builder.AddAttribute(2, nameof(IsVisible), ProtocolValue.UnlessTrue(IsVisible));
        builder.CloseElement();
    }
}
