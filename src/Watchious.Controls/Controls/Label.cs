using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// SwiftUI's Text, under MAUI's name: Razor reserves <text> (in any casing) inside @if and @foreach blocks, where
// <Text> would turn into plain markup or fail to compile (by design: https://github.com/dotnet/razor/issues/12620).
// <Label Style="TextStyle.Title">Count: @count</Label>. The content can mix literal text and values; the host joins
// it into one native text, so a value change updates just that part.
public sealed class Label : TextControl
{
    [Parameter]
    public TextStyle Style { get; set; } = TextStyle.Body;

    // With it the Label spans the width, as MAUI's does. Without it the Label is as wide as its text, and the lines of a long one
    // are aligned as its HorizontalOptions place it.
    [Parameter]
    public TextAlignment? HorizontalTextAlignment { get; set; }

    // A longer text ends with "…".
    [Parameter]
    public int? MaxLines { get; set; }

    [Parameter]
    public TextDecorations TextDecorations { get; set; }

    // SwiftUI's Text(date, style:), in place of the content. The watch keeps the text up to date by itself, also on the always-on screen,
    // and the page isn't drawn again for it.
    [Parameter]
    public DateTimeOffset? Date { get; set; }

    [Parameter]
    public DateStyle DateStyle { get; set; }

    // SwiftUI's Text(timerInterval:countsDown:), which the watch updates too: a countdown from the time between the two to 0:00, where it
    // stays.
    [Parameter]
    public DateTimeOffset? TimerStart { get; set; }

    [Parameter]
    public DateTimeOffset? TimerEnd { get; set; }

    // False counts up from 0:00, until the TimerEnd.
    [Parameter]
    public bool CountsDown { get; set; } = true;

    // What stands there while the screen is dimmed, for a value that changes too often to be right on it: "--".
    [Parameter]
    public string? AmbientText { get; set; }

    // With NumericText a counter rolls to its new number, and a timer from second to second.
    [Parameter]
    public ContentTransition ContentTransition { get; set; }

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    private protected override bool IsHeadingByDefault => Style is TextStyle.LargeTitle or TextStyle.Title;

    // Wear OS can cut only a single line there.
    private bool HasOneLine => LineBreakMode is LineBreakMode.HeadTruncation or LineBreakMode.MiddleTruncation;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(Label));
        builder.AddAttribute(1, nameof(Style), Style.ToString());
        builder.AddAttribute(2, nameof(HorizontalTextAlignment), HorizontalTextAlignment?.ToString());
        builder.AddAttribute(3, nameof(MaxLines), MaxLines > 0 && !HasOneLine ? ProtocolValue.Of(MaxLines.Value) : null);
        builder.AddAttribute(4, nameof(TextDecorations), TextDecorations == TextDecorations.None ? null : TextDecorations.ToString());
        var isTimer = builder.AddTimer(5, TimerStart, TimerEnd, CountsDown);
        var isDate = !isTimer && Date is not null;
        if (isDate)
        {
            builder.AddAttribute(8, nameof(Date), ProtocolValue.Of(Date!.Value));
            builder.AddAttribute(9, nameof(DateStyle), DateStyle.ToString());
        }

        builder.AddAttribute(10, nameof(AmbientText), ProtocolValue.UnlessEmpty(AmbientText));
        builder.AddAttribute(11, nameof(ContentTransition), ContentTransition == ContentTransition.Identity ? null : ContentTransition.ToString());
        AddViewAttributes(builder);
        AddTextAttributes(builder);
        if (!isTimer && !isDate)
        {
            builder.AddContent(ContentSequence, ChildContent);
        }

        builder.CloseElement();
    }
}
