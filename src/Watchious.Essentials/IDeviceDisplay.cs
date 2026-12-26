namespace Watchious.Essentials;

/// <summary>
/// MAUI Essentials' IDeviceDisplay: the watch's screen, and keeping the app on it while it shows something to watch, such as a
/// timer.
/// </summary>
/// <remarks>
/// Wear OS keeps the screen on (FLAG_KEEP_SCREEN_ON). ⚠️ watchOS can't stop the screen from dimming when the wrist goes down;
/// there KeepScreenOn keeps the app running and on screen in an extended runtime session, whose kind the app's csproj names
/// (WatchiousRuntimeSession: SelfCare, Mindfulness or PhysicalTherapy). Without one, setting it throws
/// FeatureNotSupportedException.
/// </remarks>
public interface IDeviceDisplay
{
    /// <summary>Whether the app stays on the screen when the user does nothing.</summary>
    /// <remarks>Each watch does it in its own way, see IDeviceDisplay.</remarks>
    bool KeepScreenOn { get; set; }

    /// <summary>The size and density of the screen.</summary>
    DisplayInfo MainDisplayInfo { get; }

    /// <summary>
    /// On Wear OS, when the density changes under the running app; in the preview, when another watch is picked. An Apple
    /// Watch's screen never changes. May come on any thread.
    /// </summary>
    event EventHandler<DisplayInfoChangedEventArgs>? MainDisplayInfoChanged;
}

/// <summary>What IDeviceDisplay.MainDisplayInfoChanged tells.</summary>
/// <param name="displayInfo">The new values.</param>
public sealed class DisplayInfoChangedEventArgs(DisplayInfo displayInfo) : EventArgs
{
    /// <summary>The new values.</summary>
    public DisplayInfo DisplayInfo => displayInfo;
}
