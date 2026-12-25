namespace Watchious.Essentials;

// The always-on display: when the wrist is lowered the watch dims the app instead of hiding it, and the app should show
// less and update rarely (watchOS's isLuminanceReduced, Wear OS's ambient mode). watchOS dims every app, and so does Wear OS
// 6 and newer. On Wear OS 5 and older, an app stays on the dimmed screen only once it uses this service, which turns ambient
// support on for its activity. The events are raised on the platform's thread; a page updates itself through InvokeAsync.
public interface IAmbientMode
{
    bool IsSupported { get; }

    bool IsAmbient { get; }

    event EventHandler<AmbientModeChangedEventArgs>? AmbientModeChanged;

    // About once a minute while the screen is dimmed: the time to show new values there. It takes a session (IRuntimeSession or a
    // workout): without one an Apple Watch pauses the app when it dims the screen, and Wear OS soon goes back to the watch face. A
    // text that only shows the time or a countdown needs none of this (Label's Date and TimerStart).
    event EventHandler? AmbientTick;
}

public sealed class AmbientModeChangedEventArgs(bool isAmbient) : EventArgs
{
    public bool IsAmbient { get; } = isAmbient;
}
