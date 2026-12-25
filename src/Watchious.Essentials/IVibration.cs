namespace Watchious.Essentials;

// MAUI Essentials' IVibration: a plain vibration of a set length. ⚠️ Wear OS only, as watchOS has none: IsSupported is false
// there and the calls throw FeatureNotSupportedException. To tell the user something, prefer IHaptics, which both watches have.
public interface IVibration
{
    bool IsSupported { get; }

    // Half a second.
    void Vibrate();

    // At most 5 seconds; a longer duration ends there.
    void Vibrate(TimeSpan duration);

    void Cancel();
}
