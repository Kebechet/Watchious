using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// An action of the page, shown where each watch has a place for it (ToolbarItemPlacement), wherever the page puts it in its markup. It
// shows its icon, or else its text.
public sealed class ToolbarItem : ComponentBase
{
    // With an Icon, what screen readers say for it.
    [Parameter]
    public string? Text { get; set; }

    [Parameter]
    public Icon? Icon { get; set; }

    // One platform's own icon, as in Image.
    [Parameter]
    public string? AppleSymbol { get; set; }

    [Parameter]
    public string? MaterialIcon { get; set; }

    [Parameter]
    public ToolbarItemPlacement Placement { get; set; }

    [Parameter]
    public bool IsEnabled { get; set; } = true;

    [Parameter]
    public bool IsVisible { get; set; } = true;

    // As every control has them (View.cs).
    [Parameter]
    public string? Description { get; set; }

    [Parameter]
    public string? Hint { get; set; }

    [Parameter]
    public string? AutomationId { get; set; }

    [Parameter]
    public EventCallback OnClick { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(ToolbarItem));
        builder.AddAttribute(1, nameof(Text), Text);
        builder.AddAttribute(2, nameof(Icon), Icon?.ToString());
        builder.AddAttribute(3, nameof(AppleSymbol), AppleSymbol);
        builder.AddAttribute(4, nameof(MaterialIcon), MaterialIcon);
        builder.AddAttribute(5, nameof(Placement), Placement == ToolbarItemPlacement.Primary ? null : Placement.ToString());
        builder.AddAttribute(6, nameof(IsEnabled), ProtocolValue.UnlessTrue(IsEnabled));
        builder.AddAttribute(7, nameof(IsVisible), ProtocolValue.UnlessTrue(IsVisible));
        builder.AddAttribute(8, nameof(Description), ProtocolValue.UnlessEmpty(Description));
        builder.AddAttribute(9, nameof(Hint), ProtocolValue.UnlessEmpty(Hint));
        builder.AddAttribute(10, nameof(AutomationId), ProtocolValue.UnlessEmpty(AutomationId));
        builder.AddAttribute(11, "onclick", OnClick);
        builder.CloseElement();
    }
}
