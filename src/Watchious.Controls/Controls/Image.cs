using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>A picture of the app, one from the web, or a system icon.</summary>
/// <remarks>
/// An image of the app comes from Resources/Images like MAUI: Source="logo" shows Resources/Images/logo.svg, or a .png or .jpg.
/// Watchious.Sdk puts the images into each platform's app; their names must be lowercase letters, digits and _, starting with a
/// letter, which is what Android requires of resource names. Without a WidthRequest or HeightRequest it has its own size, or
/// less where there is less room. With one of them, or HorizontalOptions Fill, the other side follows its proportions. Source
/// is also an https address, which the watch downloads and keeps, or what ImageSource makes of a picture's bytes. Or a system
/// icon: Icon is an SF Symbol on watchOS and a Material icon on Wear OS. A platform's own name (AppleSymbol, MaterialIcon) wins
/// over Icon there, and an icon wins over Source.
/// <code>
/// &lt;Image Source="logo" /&gt;
/// &lt;Image Icon="Icon.Heart" /&gt;
/// </code>
/// </remarks>
public sealed class Image : View
{
    /// <summary>
    /// The app's image by its file name without the extension, an https address, or what ImageSource makes of a picture's
    /// bytes.
    /// </summary>
    [Parameter]
    public string? Source { get; set; }

    /// <summary>One of the system's icons, in the style of each watch.</summary>
    [Parameter]
    public Icon? Icon { get; set; }

    /// <summary>Any SF Symbol by name, such as "figure.hiking", on watchOS.</summary>
    [Parameter]
    public string? AppleSymbol { get; set; }

    /// <summary>Any Material icon of the Rounded style by its Compose name, such as "Hiking", on Wear OS.</summary>
    [Parameter]
    public string? MaterialIcon { get; set; }

    /// <summary>The app's image that shows while the one of an https address isn't loaded, or can't be.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>How the picture is drawn into the Image. An icon always fits.</summary>
    [Parameter]
    public Aspect Aspect { get; set; }

    /// <summary>Draws an icon, or a picture's opaque parts, in one color.</summary>
    [Parameter]
    public Color? TintColor { get; set; }

    /// <inheritdoc />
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
