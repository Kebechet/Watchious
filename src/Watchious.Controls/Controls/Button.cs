using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// <Button Text="Start run" SecondaryText="5 km" Icon="Icon.Play" OnClick="StartAsync" />. Its Background wins over the Style's color.
public sealed class Button : TextControl
{
    [Parameter]
    public string? Text { get; set; }

    // A second, smaller text under the Text. A Compact button has no room for it.
    [Parameter]
    public string? SecondaryText { get; set; }

    // Before the text.
    [Parameter]
    public Icon? Icon { get; set; }

    // One platform's own icon, as in Image.
    [Parameter]
    public string? AppleSymbol { get; set; }

    [Parameter]
    public string? MaterialIcon { get; set; }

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
