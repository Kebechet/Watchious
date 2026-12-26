using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>A text: SwiftUI's Text, under MAUI's name.</summary>
/// <remarks>
/// Razor reserves &lt;text&gt; (in any casing) inside @if and @foreach blocks, where &lt;Text&gt; would turn into plain markup
/// or fail to compile (by design: <see href="https://github.com/dotnet/razor/issues/12620" />). The content can mix literal
/// text and values; the host joins it into one native text, so a value change updates just that part.
/// <code>
/// &lt;Label Style="TextStyle.Title"&gt;Count: @count&lt;/Label&gt;
/// </code>
/// </remarks>
public sealed class Label : TextControl
{
    /// <summary>The size and weight of the text, as one of the styles of the watch. Body by default.</summary>
    [Parameter]
    public TextStyle Style { get; set; } = TextStyle.Body;

    /// <summary>Where the lines of the text are.</summary>
    /// <remarks>
    /// With it the Label spans the width, as MAUI's does. Without it the Label is as wide as its text, and the lines of a long
    /// one are aligned as its HorizontalOptions place it.
    /// </remarks>
    [Parameter]
    public TextAlignment? HorizontalTextAlignment { get; set; }

    /// <summary>How many lines the text may have. A longer text ends with "…".</summary>
    [Parameter]
    public int? MaxLines { get; set; }

    /// <summary>A line under the text or through it.</summary>
    [Parameter]
    public TextDecorations TextDecorations { get; set; }

    /// <summary>A date or time, in place of the content: SwiftUI's Text(date, style:).</summary>
    /// <remarks>
    /// The watch keeps the text up to date by itself, also on the always-on screen, and the page isn't drawn again for it.
    /// </remarks>
    [Parameter]
    public DateTimeOffset? Date { get; set; }

    /// <summary>How Date is written.</summary>
    [Parameter]
    public DateStyle DateStyle { get; set; }

    /// <summary>The start of a countdown, in place of the content: SwiftUI's Text(timerInterval:countsDown:).</summary>
    /// <remarks>The watch updates it too: a countdown from the time between the two to 0:00, where it stays.</remarks>
    [Parameter]
    public DateTimeOffset? TimerStart { get; set; }

    /// <summary>The end of the countdown or of the running time.</summary>
    [Parameter]
    public DateTimeOffset? TimerEnd { get; set; }

    /// <summary>Whether the timer counts down. False counts up from 0:00, until the TimerEnd.</summary>
    [Parameter]
    public bool CountsDown { get; set; } = true;

    /// <summary>
    /// What stands there while the screen is dimmed, for a value that changes too often to be right on it: "--".
    /// </summary>
    [Parameter]
    public string? AmbientText { get; set; }

    /// <summary>
    /// How a new text replaces the old one. With NumericText a counter rolls to its new number, and a timer from second to
    /// second.
    /// </summary>
    [Parameter]
    public ContentTransition ContentTransition { get; set; }

    /// <summary>The text.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    private protected override bool IsHeadingByDefault => Style is TextStyle.LargeTitle or TextStyle.Title;

    // Wear OS can cut only a single line there.
    private bool HasOneLine => LineBreakMode is LineBreakMode.HeadTruncation or LineBreakMode.MiddleTruncation;

    /// <inheritdoc />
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
