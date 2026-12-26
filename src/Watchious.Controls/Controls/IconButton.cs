using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>A round button with only an icon.</summary>
/// <remarks>
/// Without a Description screen readers say the icon's name, which Wear OS only has in English. A WidthRequest or HeightRequest
/// alone sets both sides.
/// <code>
/// &lt;IconButton Icon="Icon.Plus" Description="Add a set" OnClick="AddSet" /&gt;
/// </code>
/// </remarks>
public sealed class IconButton : View
{
    /// <summary>The icon, in the style of each watch.</summary>
    [Parameter]
    public Icon? Icon { get; set; }

    /// <summary>An SF Symbol by its name, for watchOS. Wins over Icon there.</summary>
    [Parameter]
    public string? AppleSymbol { get; set; }

    /// <summary>A Material icon by its name, for Wear OS. Wins over Icon there.</summary>
    [Parameter]
    public string? MaterialIcon { get; set; }

    /// <summary>
    /// The icon's color. Without it the icon has the color of the Style, or on a Background black or white, whichever can be
    /// seen on it.
    /// </summary>
    [Parameter]
    public Color? IconColor { get; set; }

    /// <summary>How the button looks. By default as the watch's own buttons do.</summary>
    [Parameter]
    public ButtonStyle Style { get; set; }

    /// <summary>What the button does, such as deleting something, which the watch shows in its own way.</summary>
    [Parameter]
    public ButtonRole? Role { get; set; }

    /// <summary>Whether the button is a smaller one, for what isn't often needed.</summary>
    [Parameter]
    public ButtonSize Size { get; set; }

    /// <summary>The user tapped the button.</summary>
    [Parameter]
    public EventCallback OnClick { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(IconButton));
        builder.AddAttribute(1, nameof(Icon), Icon?.ToString());
        builder.AddAttribute(2, nameof(AppleSymbol), AppleSymbol);
        builder.AddAttribute(3, nameof(MaterialIcon), MaterialIcon);
        builder.AddAttribute(4, nameof(Style), Style == ButtonStyle.Automatic ? null : Style.ToString());
        builder.AddAttribute(5, nameof(Role), Role?.ToString());
        builder.AddAttribute(6, nameof(Size), Size == ButtonSize.Automatic ? null : Size.ToString());
        builder.AddAttribute(7, "onclick", OnClick);
        AddViewAttributes(builder);
        AddTextColor(builder, IconColor);
        builder.CloseElement();
    }
}
