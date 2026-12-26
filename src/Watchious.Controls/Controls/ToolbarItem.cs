using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>
/// An action of the page, shown where each watch has a place for it (ToolbarItemPlacement), wherever the page puts it in its
/// markup. It shows its icon, or else its text.
/// </summary>
public sealed class ToolbarItem : ComponentBase
{
    /// <summary>The button's text. With an Icon, what screen readers say for it.</summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>The icon, in the style of each watch.</summary>
    [Parameter]
    public Icon? Icon { get; set; }

    /// <summary>An SF Symbol by its name, for watchOS. Wins over Icon there.</summary>
    [Parameter]
    public string? AppleSymbol { get; set; }

    /// <summary>A Material icon by its name, for Wear OS. Wins over Icon there.</summary>
    [Parameter]
    public string? MaterialIcon { get; set; }

    /// <summary>Where the button is on the page.</summary>
    [Parameter]
    public ToolbarItemPlacement Placement { get; set; }

    /// <summary>Whether the button can be tapped.</summary>
    [Parameter]
    public bool IsEnabled { get; set; } = true;

    /// <summary>Whether the button is there.</summary>
    [Parameter]
    public bool IsVisible { get; set; } = true;

    /// <summary>What VoiceOver and TalkBack say for the button, instead of its text.</summary>
    [Parameter]
    public string? Description { get; set; }

    /// <summary>What the button does, said after its name: "Starts a new workout".</summary>
    [Parameter]
    public string? Hint { get; set; }

    /// <summary>What UI tests find the button by. Nobody sees or hears it.</summary>
    [Parameter]
    public string? AutomationId { get; set; }

    /// <summary>The user tapped the button.</summary>
    [Parameter]
    public EventCallback OnClick { get; set; }

    /// <inheritdoc />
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
