using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>An action of a SwipeView: a button with an icon beside the row.</summary>
public sealed class SwipeItem : ComponentBase
{
    /// <summary>
    /// What the action does: "Delete". What screen readers say for it, and what Wear OS shows during a swipe across the whole
    /// row. Without an icon, the button's text.
    /// </summary>
    [Parameter, EditorRequired]
    public string? Text { get; set; }

    /// <summary>The icon, in the style of each watch. Without one, a destructive action has a trash can.</summary>
    [Parameter]
    public Icon? Icon { get; set; }

    /// <summary>An SF Symbol by its name, for watchOS. Wins over Icon there.</summary>
    [Parameter]
    public string? AppleSymbol { get; set; }

    /// <summary>A Material icon by its name, for Wear OS. Wins over Icon there.</summary>
    [Parameter]
    public string? MaterialIcon { get; set; }

    /// <summary>Whether the action deletes something. Its button is red then, unless it has a BackgroundColor.</summary>
    [Parameter]
    public bool IsDestructive { get; set; }

    /// <summary>The color of the button, instead of the watch's own.</summary>
    [Parameter]
    public Color? BackgroundColor { get; set; }

    /// <summary>Whether the action is there.</summary>
    [Parameter]
    public bool IsVisible { get; set; } = true;

    /// <summary>What UI tests find the action by. Nobody sees or hears it.</summary>
    [Parameter]
    public string? AutomationId { get; set; }

    /// <summary>The user tapped the action, or on Wear OS swiped across the whole row.</summary>
    [Parameter]
    public EventCallback OnInvoked { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        var icon = Icon ?? (IsDestructive ? Controls.Icon.Delete : null);
        builder.OpenElement(0, nameof(SwipeItem));
        builder.AddAttribute(1, nameof(Text), Text);
        builder.AddAttribute(2, nameof(Icon), icon?.ToString());
        builder.AddAttribute(3, nameof(AppleSymbol), AppleSymbol);
        builder.AddAttribute(4, nameof(MaterialIcon), MaterialIcon);
        builder.AddAttribute(5, nameof(IsDestructive), IsDestructive ? ProtocolValue.Of(true) : null);
        builder.AddAttribute(6, "Background", Brush.ToProtocol(null, BackgroundColor));
        builder.AddAttribute(7, "TextColor", ReadableColor.On(null, BackgroundColor)?.ToProtocol());
        builder.AddAttribute(8, nameof(IsVisible), ProtocolValue.UnlessTrue(IsVisible));
        builder.AddAttribute(9, nameof(AutomationId), ProtocolValue.UnlessEmpty(AutomationId));
        builder.AddAttribute(10, "onclick", OnInvoked);
        builder.CloseElement();
    }
}
