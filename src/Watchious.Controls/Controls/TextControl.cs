using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// What a control that shows a text has, under MAUI's names.
public abstract class TextControl : View
{
    // Behind View's attributes and before the content.
    private const int FirstSequence = 130;

    private protected TextControl()
    {
    }

    // Without it the text has the platform's color, or on a Background black or white, whichever can be read on it.
    [Parameter]
    public Color? TextColor { get; set; }

    // Grows with the text size the user picked in the watch's settings.
    [Parameter]
    public double? FontSize { get; set; }

    [Parameter]
    public FontAttributes FontAttributes { get; set; }

    [Parameter]
    public LineBreakMode LineBreakMode { get; set; }

    private protected void AddTextAttributes(RenderTreeBuilder builder)
    {
        AddTextColor(builder, TextColor);
        builder.AddAttribute(FirstSequence, nameof(FontSize), FontSize > 0 ? ProtocolValue.OfSize(FontSize) : null);
        builder.AddAttribute(FirstSequence + 1, nameof(FontAttributes), FontAttributes == FontAttributes.None ? null : FontAttributes.ToString());
        builder.AddAttribute(FirstSequence + 2, nameof(LineBreakMode), LineBreakMode == LineBreakMode.WordWrap ? null : LineBreakMode.ToString());
    }
}
