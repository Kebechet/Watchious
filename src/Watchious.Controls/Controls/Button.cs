using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>A button with a text, and an icon before it.</summary>
/// <remarks>
/// Its Background wins over the Style's color.
/// <code>
/// &lt;Button Text="Start run" SecondaryText="5 km" Icon="Icon.Play" OnClick="StartAsync" /&gt;
/// </code>
/// </remarks>
public sealed class Button : TextControl
{
    /// <summary>The button's text.</summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>A second, smaller text under the Text. A Compact button has no room for it.</summary>
    [Parameter]
    public string? SecondaryText { get; set; }

    /// <summary>The icon before the text, in the style of each watch.</summary>
    [Parameter]
    public Icon? Icon { get; set; }

    /// <summary>An SF Symbol by its name, for watchOS. Wins over Icon there.</summary>
    [Parameter]
    public string? AppleSymbol { get; set; }

    /// <summary>A Material icon by its name, for Wear OS. Wins over Icon there.</summary>
    [Parameter]
    public string? MaterialIcon { get; set; }

    /// <summary>How the button looks. By default as the watch's own buttons do.</summary>
    [Parameter]
    public ButtonStyle Style { get; set; }

    /// <summary>What the button does, such as deleting something, which the watch shows in its own way.</summary>
    [Parameter]
    public ButtonRole? Role { get; set; }

    /// <summary>Whether the button is a lower one, for what isn't often needed.</summary>
    [Parameter]
    public ButtonSize Size { get; set; }

    /// <summary>The user tapped the button.</summary>
    [Parameter]
    public EventCallback OnClick { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(Button));
        builder.AddAttribute(1, nameof(Text), Text);
        builder.AddAttribute(2, "onclick", OnClick);
        builder.AddAttribute(3, nameof(SecondaryText), ProtocolValue.UnlessEmpty(SecondaryText));
        builder.AddAttribute(4, nameof(Icon), Icon?.ToString());
        builder.AddAttribute(5, nameof(AppleSymbol), AppleSymbol);
        builder.AddAttribute(6, nameof(MaterialIcon), MaterialIcon);
        builder.AddAttribute(7, nameof(Style), Style == ButtonStyle.Automatic ? null : Style.ToString());
        builder.AddAttribute(8, nameof(Role), Role?.ToString());
        builder.AddAttribute(9, nameof(Size), Size == ButtonSize.Automatic ? null : Size.ToString());
        AddViewAttributes(builder);
        AddTextAttributes(builder);
        builder.CloseElement();
    }
}
