namespace Watchious.Essentials;

public interface IHaptics
{
    // watchOS plays its own haptic for each kind; Wear OS plays a vibration of its own for each.
    void Play(HapticFeedback feedback);
}

public enum HapticFeedback
{
    Click,
    Success,
    Failure,
    Notification,
    Start,
    Stop,
    Retry,
    DirectionUp,
    DirectionDown,

    // ⚠️ watchOS plays the navigation ones only while the app runs a continuous background location session:
    // https://developer.apple.com/documentation/watchkit/wkhaptictype/navigationleftturn
    NavigationLeftTurn,
    NavigationRightTurn,

    // A new step on the way that is neither: go straight on, take the exit.
    NavigationGenericManeuver,
}
