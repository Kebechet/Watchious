namespace Watchious.Essentials;

/// <summary>
/// Water Lock of an Apple Watch, which keeps water from tapping the screen. IsSupported is false on Wear OS, which has no such
/// API, and on an Apple Watch that isn't made for swimming.
/// </summary>
public interface IWaterLock
{
    /// <summary>Whether the watch has a Water Lock that an app can turn on.</summary>
    bool IsSupported { get; }

    /// <summary>Whether Water Lock is on now.</summary>
    bool IsEnabled { get; }

    /// <summary>Turns Water Lock on.</summary>
    /// <remarks>
    /// watchOS turns it on only for an app on the screen that runs a workout or listens to the location, and otherwise does
    /// nothing. Only the user can turn it off again, with the Digital Crown.
    /// </remarks>
    /// <exception cref="FeatureNotSupportedException">IsSupported is false.</exception>
    void Enable();
}
