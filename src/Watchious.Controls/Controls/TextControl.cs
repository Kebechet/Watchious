using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>What a control that shows a text has, under MAUI's names.</summary>
public abstract class TextControl : View
{
    // Behind View's attributes and before the content.
    private const int FirstSequence = 140;

    private protected TextControl()
    {
    }

    /// <summary>
    /// The text's color. Without it the text has the platform's color, or on a Background black or white, whichever can be read
    /// on it.
    /// </summary>
    [Parameter]
    public Color? TextColor { get; set; }

    /// <summary>
    /// The text's size, in place of the Style's. Grows with the text size the user picked in the watch's settings.
    /// </summary>
    [Parameter]
    public double? FontSize { get; set; }

    /// <summary>
    /// The name of one of the app's own fonts (WatchiousAppBuilder.ConfigureFonts). Without it the text has the watch's font.
    /// </summary>
    [Parameter]
    public string? FontFamily { get; set; }

    /// <summary>
    /// Bold or italic letters, or both. An Apple Watch only draws those that a FontFamily's own files have.
    /// </summary>
    [Parameter]
    public FontAttributes FontAttributes { get; set; }

    /// <summary>What happens to a text that is longer than its line.</summary>
    [Parameter]
    public LineBreakMode LineBreakMode { get; set; }

    private protected void AddTextAttributes(RenderTreeBuilder builder)
    {
        AddTextColor(builder, TextColor);
        builder.AddAttribute(FirstSequence, nameof(FontSize), FontSize > 0 ? ProtocolValue.OfSize(FontSize) : null);
        builder.AddAttribute(FirstSequence + 1, nameof(FontAttributes), FontAttributes == FontAttributes.None ? null : FontAttributes.ToString());
        builder.AddAttribute(FirstSequence + 2, nameof(LineBreakMode), LineBreakMode == LineBreakMode.WordWrap ? null : LineBreakMode.ToString());
        builder.AddAttribute(FirstSequence + 3, nameof(FontFamily), ProtocolValue.UnlessEmpty(FontFamily));
    }
}
