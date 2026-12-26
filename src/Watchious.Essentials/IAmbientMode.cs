namespace Watchious.Essentials;

/// <summary>
/// The always-on display: when the wrist is lowered the watch dims the app instead of hiding it, and the app should show less
/// and update rarely (watchOS's isLuminanceReduced, Wear OS's ambient mode). watchOS dims every app, and so does Wear OS 6 and
/// newer.
/// </summary>
/// <remarks>
/// On Wear OS 5 and older, an app stays on the dimmed screen only once it uses this service, which turns ambient support on for
/// its activity. The events are raised on the platform's thread; a page updates itself through InvokeAsync.
/// </remarks>
public interface IAmbientMode
{
    /// <summary>Whether the platform has an always-on display. True on both watches and in the preview.</summary>
    bool IsSupported { get; }

    /// <summary>Whether the screen is dimmed now.</summary>
    bool IsAmbient { get; }

    /// <summary>The screen was dimmed, or is bright again.</summary>
    event EventHandler<AmbientModeChangedEventArgs>? AmbientModeChanged;

    /// <summary>About once a minute while the screen is dimmed: the time to show new values there.</summary>
    /// <remarks>
    /// It takes a session (IRuntimeSession or a workout): without one an Apple Watch pauses the app when it dims the screen,
    /// and Wear OS soon goes back to the watch face. A text that only shows the time or a countdown needs none of this (Label's
    /// Date and TimerStart).
    /// </remarks>
    event EventHandler? AmbientTick;
}

/// <summary>What IAmbientMode.AmbientModeChanged tells.</summary>
/// <param name="isAmbient">Whether the screen is dimmed now.</param>
public sealed class AmbientModeChangedEventArgs(bool isAmbient) : EventArgs
{
    /// <summary>Whether the screen is dimmed now.</summary>
    public bool IsAmbient { get; } = isAmbient;
}
