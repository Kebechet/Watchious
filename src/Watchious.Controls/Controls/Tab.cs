using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>
/// One page of a TabView. It has all that a page has: a List of its own that scrolls, controls placed by their options,
/// ToolbarItems.
/// </summary>
public sealed class Tab : ComponentBase
{
    /// <summary>The title while the tab is shown. Without one it shows the page's Title.</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>The color behind the whole screen, like a page's. Without one it shows the page's background.</summary>
    [Parameter]
    public Color? BackgroundColor { get; set; }

    /// <summary>What is behind the whole screen, such as a gradient. Wins over BackgroundColor.</summary>
    [Parameter]
    public Brush? Background { get; set; }

    /// <summary>What the tab shows.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(Tab));
        builder.AddAttribute(1, nameof(Title), ProtocolValue.UnlessEmpty(Title));
        builder.AddAttribute(2, nameof(Background), Brush.ToProtocol(Background, BackgroundColor));
        builder.AddContent(3, ChildContent);
        builder.CloseElement();
    }
}
