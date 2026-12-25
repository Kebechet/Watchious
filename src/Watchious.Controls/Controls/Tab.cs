using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// One page of a TabView. It has all that a page has: a List of its own that scrolls, controls placed by their options, ToolbarItems.
public sealed class Tab : ComponentBase
{
    // Without one it shows the page's Title.
    [Parameter]
    public string? Title { get; set; }

    // Behind the whole screen, like a page's. Without one it shows the page's background.
    [Parameter]
    public Color? BackgroundColor { get; set; }

    // Wins over BackgroundColor.
    [Parameter]
    public Brush? Background { get; set; }

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(Tab));
        builder.AddAttribute(1, nameof(Title), ProtocolValue.UnlessEmpty(Title));
        builder.AddAttribute(2, nameof(Background), Brush.ToProtocol(Background, BackgroundColor));
        builder.AddContent(3, ChildContent);
        builder.CloseElement();
    }
}
