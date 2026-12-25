using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// An image of the app, from Resources/Images like MAUI: <Image Source="logo" /> shows Resources/Images/logo.svg, or a .png or .jpg.
// Watchious.Sdk puts the images into each platform's app; their names must be lowercase letters, digits and _,
// starting with a letter, which is what Android requires of resource names. Without a WidthRequest or HeightRequest it has its own
// size, or less where there is less room. With one of them, or HorizontalOptions Fill, the other side follows its proportions.
// Source is also an https address, which the watch downloads and keeps, or what ImageSource makes of a picture's bytes.
// Or a system icon: <Image Icon="Icon.Heart" /> is an SF Symbol on watchOS and a Material icon on Wear OS. A platform's
// own name (AppleSymbol, MaterialIcon) wins over Icon there, and an icon wins over Source.
public sealed class Image : View
{
    // The file name without its extension.
    [Parameter]
    public string? Source { get; set; }

    [Parameter]
    public Icon? Icon { get; set; }

    // Any SF Symbol by name, such as "figure.hiking", on watchOS.
    [Parameter]
    public string? AppleSymbol { get; set; }

    // Any Material icon of the Rounded style by its Compose name, such as "Hiking", on Wear OS.
    [Parameter]
    public string? MaterialIcon { get; set; }

    // The app's image that shows while the one of an https address isn't loaded, or can't be.
    [Parameter]
    public string? Placeholder { get; set; }

    // How the picture is drawn into the Image. An icon always fits.
    [Parameter]
    public Aspect Aspect { get; set; }

    // Draws an icon, or a picture's opaque parts, in one color.
    [Parameter]
    public Color? TintColor { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(Image));
        builder.AddAttribute(1, nameof(Source), Source);
        builder.AddAttribute(2, nameof(Icon), Icon?.ToString());
        builder.AddAttribute(3, nameof(AppleSymbol), AppleSymbol);
        builder.AddAttribute(4, nameof(MaterialIcon), MaterialIcon);
        builder.AddAttribute(5, nameof(Aspect), Aspect == Aspect.AspectFit ? null : Aspect.ToString());
        builder.AddAttribute(6, nameof(TintColor), TintColor?.ToProtocol());
        builder.AddAttribute(7, nameof(Placeholder), Placeholder);
        AddViewAttributes(builder);
        builder.CloseElement();
    }
}
