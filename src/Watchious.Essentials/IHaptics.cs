namespace Watchious.Essentials;

/// <summary>Taps on the wrist that say something, each with a meaning of its own.</summary>
/// <remarks>
/// <code>
/// Haptics.Play(HapticFeedback.Success);
/// </code>
/// </remarks>
public interface IHaptics
{
    /// <summary>Plays a haptic.</summary>
    /// <remarks>watchOS plays its own haptic for each kind; Wear OS plays a vibration of its own for each.</remarks>
    /// <param name="feedback">What it tells the user.</param>
    void Play(HapticFeedback feedback);
}

/// <summary>What a haptic tells the user.</summary>
public enum HapticFeedback
{
    /// <summary>A light tap, such as for a step of a value.</summary>
    Click,

    /// <summary>Something went well.</summary>
    Success,

    /// <summary>Something went wrong.</summary>
    Failure,

    /// <summary>Something has come that the user should look at.</summary>
    Notification,

    /// <summary>Something begins, such as a workout.</summary>
    Start,

    /// <summary>Something ends.</summary>
    Stop,

    /// <summary>It didn't work this time: the user should try again.</summary>
    Retry,

    /// <summary>A value went up, or above a limit.</summary>
    DirectionUp,

    /// <summary>A value went down, or below a limit.</summary>
    DirectionDown,

    /// <summary>Turn left.</summary>
    /// <remarks>
    /// ⚠️ watchOS plays the navigation ones only while the app runs a continuous background location session:
    /// <see href="https://developer.apple.com/documentation/watchkit/wkhaptictype/navigationleftturn" />
    /// </remarks>
    NavigationLeftTurn,

    /// <summary>Turn right.</summary>
    /// <remarks>⚠️ On watchOS as NavigationLeftTurn.</remarks>
    NavigationRightTurn,

    /// <summary>A new step on the way that is neither: go straight on, take the exit.</summary>
    /// <remarks>⚠️ On watchOS as NavigationLeftTurn.</remarks>
    NavigationGenericManeuver,
}
