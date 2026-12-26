namespace Watchious.Essentials;

/// <summary>What the user has turned on in the watch's accessibility settings.</summary>
/// <remarks>
/// The controls follow them by themselves: Animation and Transition change at once with less motion. An app needs this for what
/// it draws or moves itself, such as a page that turns by a timer. A screen reader reads the controls without it.
/// </remarks>
public interface IAccessibilitySettings
{
    /// <summary>
    /// Whether the user wants less motion: Reduce Motion on watchOS; on Wear OS, the watch's setting for less motion or no
    /// animations.
    /// </summary>
    bool IsReduceMotionEnabled { get; }

    /// <summary>
    /// Whether the user wants fewer see-through parts: Reduce Transparency on watchOS. Wear OS has no such setting, so it is
    /// false there.
    /// </summary>
    bool IsReduceTransparencyEnabled { get; }

    /// <summary>
    /// Whether the user wants more contrast: Increase Contrast on watchOS, high contrast text on Wear OS. Android tells it to
    /// apps since Wear OS 6 (API 36), so it is false on older ones.
    /// </summary>
    bool IsHighContrastEnabled { get; }

    /// <summary>Whether VoiceOver or TalkBack is running.</summary>
    bool IsScreenReaderEnabled { get; }

    /// <summary>One of them has changed. Raised on the platform's thread; a page updates itself through InvokeAsync.</summary>
    event EventHandler? SettingsChanged;
}
