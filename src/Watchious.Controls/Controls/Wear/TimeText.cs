using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Watchious.Controls;

namespace Wear;

/// <summary>The time along the top of a Wear OS screen.</summary>
/// <remarks>
/// Every page shows it: from Wear OS 8 on in the watch's own status bar, before that drawn by the app. A TimeText anywhere in a page puts its
/// Text before the time while that page is shown, which the app then draws itself on every watch, or takes the time away for a page that needs the
/// whole screen, such as a game. Wear OS only: watchOS keeps its clock in the corner.
/// </remarks>
public sealed class TimeText : ComponentBase
{
    /// <summary>A text before the time. With one, the page has no status bar.</summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>Whether the page shows the time. False also hides the status bar, and the content can start higher.</summary>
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
