using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// The TimerStart, TimerEnd and CountsDown of a Label or a ProgressView, which the watch updates by itself.
internal static class TimerInterval
{
    // Takes three sequence numbers. False without a timer.
    public static bool AddTimer(this RenderTreeBuilder builder, int sequence, DateTimeOffset? start, DateTimeOffset? end, bool countsDown)
    {
        if (start is null && end is null)
        {
            return false;
        }

        if (start is null || end is null)
        {
            throw new InvalidOperationException("A timer needs both a TimerStart and a TimerEnd. A Label counts up without an end with Date and DateStyle.Timer.");
        }

        builder.AddAttribute(sequence, nameof(Label.TimerStart), ProtocolValue.Of(start.Value));
        // SwiftUI stops the app over an end before its start.
        builder.AddAttribute(sequence + 1, nameof(Label.TimerEnd), ProtocolValue.Of(end > start ? end.Value : start.Value));
        builder.AddAttribute(sequence + 2, nameof(Label.CountsDown), ProtocolValue.UnlessTrue(countsDown));
        return true;
    }
}
