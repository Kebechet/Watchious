using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// A round button with only an icon: <IconButton Icon="Icon.Plus" Description="Add a set" OnClick="AddSet" />. Without a Description
// screen readers say the icon's name, which Wear OS only has in English. A WidthRequest or HeightRequest alone sets both sides.
public sealed class IconButton : View
{
    [Parameter]
    public Icon? Icon { get; set; }

    // One platform's own icon, as in Image.
    [Parameter]
    public string? AppleSymbol { get; set; }

    [Parameter]
    public string? MaterialIcon { get; set; }

    // Without it the icon has the color of the Style, or on a Background black or white, whichever can be seen on it.
    [Parameter]
    public Color? IconColor { get; set; }

    [Parameter]
    public ButtonStyle Style { get; set; }

    [Parameter]
    public ButtonRole? Role { get; set; }

    [Parameter]
    public ButtonSize Size { get; set; }

    [Parameter]
    public EventCallback OnClick { get; set; }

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
