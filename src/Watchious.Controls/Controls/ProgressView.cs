using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>
/// How far something is, as a bar or a ring: a Value from 0 to 1, or a time that runs by itself from TimerStart to TimerEnd.
/// </summary>
public sealed class ProgressView : View
{
    /// <summary>How far it is, from 0 to 1. Without a value the progress is indeterminate, shown as a spinner.</summary>
    [Parameter]
    public double? Value { get; set; }

    /// <summary>
    /// The start of a time that runs by itself, in place of the Value: SwiftUI's ProgressView(timerInterval:countsDown:).
    /// </summary>
    /// <remarks>The watch empties it from the one to the other by itself, and the page isn't drawn again for it.</remarks>
    [Parameter]
    public DateTimeOffset? TimerStart { get; set; }

    /// <summary>When the time that runs by itself is over.</summary>
    [Parameter]
    public DateTimeOffset? TimerEnd { get; set; }

    /// <summary>Whether the running time empties the bar or ring. False fills it.</summary>
    [Parameter]
    public bool CountsDown { get; set; } = true;

    /// <summary>What the progress is about, such as "Loading".</summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>A bar or a ring.</summary>
    [Parameter]
    public ProgressViewStyle Style { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(ProgressView));
        var isTimer = TimerStart is not null || TimerEnd is not null;
        builder.AddAttribute(1, nameof(Value), ProtocolValue.Of(Value is null || isTimer ? null : Math.Clamp(Value.Value, 0, 1)));
        builder.AddAttribute(2, nameof(Text), Text);
        builder.AddAttribute(3, nameof(Style), Style.ToString());
        builder.AddTimer(4, TimerStart, TimerEnd, CountsDown);
        AddViewAttributes(builder);
        builder.CloseElement();
    }
}

/// <summary>How a ProgressView looks.</summary>
public enum ProgressViewStyle
{
    /// <summary>Each platform's own: SwiftUI shows a bar for progress with a value, Wear OS a ring.</summary>
    Automatic,

    /// <summary>A bar across the width.</summary>
    Linear,

    /// <summary>A ring.</summary>
    Circular,
}
