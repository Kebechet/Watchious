namespace Watchious.Essentials;

// What the user has turned on in the watch's accessibility settings. The controls follow them by themselves: Animation and Transition
// change at once with less motion. An app needs this for what it draws or moves itself, such as a page that turns by a timer. A
// screen reader reads the controls without it.
public interface IAccessibilitySettings
{
    // Reduce Motion on watchOS; on Wear OS, the watch's setting for less motion or no animations.
    bool IsReduceMotionEnabled { get; }

    // Reduce Transparency on watchOS. Wear OS has no such setting, so it is false there.
    bool IsReduceTransparencyEnabled { get; }

    // Increase Contrast on watchOS, high contrast text on Wear OS. Android tells it to apps since Wear OS 6 (API 36), so it is false
    // on older ones.
    bool IsHighContrastEnabled { get; }

    // VoiceOver or TalkBack is running.
    bool IsScreenReaderEnabled { get; }

    // One of them has changed. Raised on the platform's thread; a page updates itself through InvokeAsync.
    event EventHandler? SettingsChanged;
}
