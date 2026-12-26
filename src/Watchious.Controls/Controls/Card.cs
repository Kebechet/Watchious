using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>
/// What belongs together, such as one run of a list. Material's card on Wear OS. On an Apple Watch it is a List's row, or
/// outside a List a platter.
/// </summary>
/// <remarks>
/// It is as wide as there is space, unless it has a WidthRequest, and its content starts at its left side.
/// <code>
/// &lt;Card Title="Morning run" Time="7:30" OnClick="OpenAsync"&gt;
///     &lt;Label&gt;5 km&lt;/Label&gt;
/// &lt;/Card&gt;
/// </code>
/// </remarks>
public sealed class Card : View
{
    /// <summary>The first line, such as a name.</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>
    /// A second line, smaller, under the Title. Wear OS has it under the content, as all of Material's cards.
    /// </summary>
    [Parameter]
    public string? Subtitle { get; set; }

    /// <summary>When it was, such as "7:30" or "2 h ago": small, beside the Title or above it.</summary>
    [Parameter]
    public string? Time { get; set; }

    /// <summary>The icon before the Title, in the style of each watch.</summary>
    [Parameter]
    public Icon? Icon { get; set; }

    /// <summary>An SF Symbol by its name, for watchOS. Wins over Icon there.</summary>
    [Parameter]
    public string? AppleSymbol { get; set; }

    /// <summary>A Material icon by its name, for Wear OS. Wins over Icon there.</summary>
    [Parameter]
    public string? MaterialIcon { get; set; }

    /// <summary>How the card looks: on a color of its own, or with a line around it.</summary>
    [Parameter]
    public CardStyle Style { get; set; }

    /// <summary>
    /// A picture that fills the card, darker so that its texts can be read: an app's image or an https address, like an Image's
    /// Source. The Background shows while one of an address isn't loaded, or can't be.
    /// </summary>
    [Parameter]
    public string? BackgroundImageSource { get; set; }

    /// <summary>The user tapped the card. With it the whole card is a button.</summary>
    [Parameter]
    public EventCallback OnClick { get; set; }

    /// <summary>What is in the card, under its title.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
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
