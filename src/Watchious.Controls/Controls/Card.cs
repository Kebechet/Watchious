using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// What belongs together, such as one run of a list: <Card Title="Morning run" Time="7:30" OnClick="OpenAsync"><Label>5 km</Label></Card>.
// Material's card on Wear OS. On an Apple Watch it is a List's row, or outside a List a platter. It is as wide as there is space, unless it
// has a WidthRequest, and its content starts at its left side.
public sealed class Card : View
{
    [Parameter]
    public string? Title { get; set; }

    // Smaller, under the Title. Wear OS has it under the content, as all of Material's cards.
    [Parameter]
    public string? Subtitle { get; set; }

    // When it was, such as "7:30" or "2 h ago": small, beside the Title or above it.
    [Parameter]
    public string? Time { get; set; }

    // Before the Title.
    [Parameter]
    public Icon? Icon { get; set; }

    // One platform's own icon, as in Image.
    [Parameter]
    public string? AppleSymbol { get; set; }

    [Parameter]
    public string? MaterialIcon { get; set; }

    [Parameter]
    public CardStyle Style { get; set; }

    // A picture that fills the card, darker so that its texts can be read: an app's image or an https address, like an Image's Source.
    // The Background shows while one of an address isn't loaded, or can't be.
    [Parameter]
    public string? BackgroundImageSource { get; set; }

    // Makes the whole card a button.
    [Parameter]
    public EventCallback OnClick { get; set; }

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(Card));
        builder.AddAttribute(1, nameof(Title), ProtocolValue.UnlessEmpty(Title));
        builder.AddAttribute(2, "onclick", OnClick);
        builder.AddAttribute(3, nameof(Subtitle), ProtocolValue.UnlessEmpty(Subtitle));
        builder.AddAttribute(4, nameof(Time), ProtocolValue.UnlessEmpty(Time));
        builder.AddAttribute(5, nameof(Icon), Icon?.ToString());
        builder.AddAttribute(6, nameof(AppleSymbol), AppleSymbol);
        builder.AddAttribute(7, nameof(MaterialIcon), MaterialIcon);
        builder.AddAttribute(8, nameof(Style), Style == CardStyle.Filled ? null : Style.ToString());
        builder.AddAttribute(9, nameof(BackgroundImageSource), ProtocolValue.UnlessEmpty(BackgroundImageSource));
        AddViewAttributes(builder);
        AddTextColor(builder);
        builder.AddContent(ContentSequence, ChildContent);
        builder.CloseElement();
    }
}
