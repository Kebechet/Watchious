namespace Watchious.Essentials;

// MAUI Essentials' IDeviceDisplay: the watch's screen, and keeping the app on it while it shows something to watch, such as a
// timer. Wear OS keeps the screen on (FLAG_KEEP_SCREEN_ON). ⚠️ watchOS can't stop the screen from dimming when the wrist goes
// down; there KeepScreenOn keeps the app running and on screen in an extended runtime session, whose kind the
// app's csproj names (WatchiousRuntimeSession: SelfCare, Mindfulness or PhysicalTherapy). Without one, setting it
// throws FeatureNotSupportedException.
public interface IDeviceDisplay
{
    bool KeepScreenOn { get; set; }

    DisplayInfo MainDisplayInfo { get; }

    // On Wear OS, when the density changes under the running app; in the preview, when another watch is picked. An Apple Watch's
    // screen never changes. May come on any thread.
    event EventHandler<DisplayInfoChangedEventArgs>? MainDisplayInfoChanged;
}

public sealed class DisplayInfoChangedEventArgs(DisplayInfo displayInfo) : EventArgs
{
    public DisplayInfo DisplayInfo => displayInfo;
}
