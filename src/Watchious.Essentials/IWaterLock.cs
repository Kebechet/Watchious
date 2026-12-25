namespace Watchious.Essentials;

// Water Lock of an Apple Watch, which keeps water from tapping the screen. IsSupported is false on Wear OS, which has no such API, and on
// an Apple Watch that isn't made for swimming.
public interface IWaterLock
{
    bool IsSupported { get; }

    bool IsEnabled { get; }

    // watchOS turns it on only for an app on the screen that runs a workout or listens to the location, and otherwise does nothing.
    // Only the user can turn it off again, with the Digital Crown. Throws FeatureNotSupportedException where IsSupported is false.
    void Enable();
}
