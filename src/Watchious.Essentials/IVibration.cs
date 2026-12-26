namespace Watchious.Essentials;

/// <summary>MAUI Essentials' IVibration: a plain vibration of a set length.</summary>
/// <remarks>
/// ⚠️ Wear OS only, as watchOS has none: IsSupported is false there and the calls throw FeatureNotSupportedException. To tell
/// the user something, prefer IHaptics, which both watches have.
/// </remarks>
public interface IVibration
{
    /// <summary>Whether the watch can vibrate for a set time. False on watchOS.</summary>
    bool IsSupported { get; }

    /// <summary>Vibrates for half a second.</summary>
    void Vibrate();

    /// <summary>Vibrates for a set time.</summary>
    /// <param name="duration">How long. At most 5 seconds; a longer duration ends there.</param>
    void Vibrate(TimeSpan duration);

    /// <summary>Stops the vibration.</summary>
    void Cancel();
}
