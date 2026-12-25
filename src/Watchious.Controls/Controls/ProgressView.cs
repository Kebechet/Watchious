using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

public sealed class ProgressView : View
{
    // From 0 to 1. Without a value the progress is indeterminate, shown as a spinner.
    [Parameter]
    public double? Value { get; set; }

    // SwiftUI's ProgressView(timerInterval:countsDown:), in place of the Value: the watch empties it from the one to the other by itself,
    // and the page isn't drawn again for it.
    [Parameter]
    public DateTimeOffset? TimerStart { get; set; }

    [Parameter]
    public DateTimeOffset? TimerEnd { get; set; }

    // False fills it.
    [Parameter]
    public bool CountsDown { get; set; } = true;

    [Parameter]
    public string? Text { get; set; }

    [Parameter]
    public ProgressViewStyle Style { get; set; }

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

public enum ProgressViewStyle
{
    // Each platform's own: SwiftUI shows a bar for progress with a value, Wear OS a ring.
    Automatic,
    Linear,
    Circular,
}
