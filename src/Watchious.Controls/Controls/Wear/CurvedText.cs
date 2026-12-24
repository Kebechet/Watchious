using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Watchious.Controls;

namespace Wear;

// Text that follows the bottom edge of a round Wear OS screen while its page is shown, wherever it is in the page; the
// top edge is the clock's (TimeText). It shares the bottom with the page's Primary ToolbarItem, so a page has one or the other. Wear
// OS only: such controls are in the top-level namespace Wear, so that markup names the platform. Razor finds <Wear.CurvedText> only by its
// full name, and a Watchious.Controls.Wear namespace would make it <Watchious.Controls.Wear.CurvedText>.
public sealed class CurvedText : ComponentBase
{
    [Parameter]
    public string? Text { get; set; }

    [Parameter]
    public bool IsVisible { get; set; } = true;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "Wear.CurvedText");
        builder.AddAttribute(1, nameof(Text), Text);
        builder.AddAttribute(2, nameof(IsVisible), ProtocolValue.UnlessTrue(IsVisible));
        builder.CloseElement();
    }
}
