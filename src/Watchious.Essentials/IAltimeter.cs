namespace Watchious.Essentials;

/// <summary>
/// How far the watch goes up and down, from the air pressure (MAUI has no altimeter): CMAltimeter on watchOS, the pressure sensor on
/// Wear OS.
/// </summary>
/// <remarks>
/// StartAsync asks for the permission Motion &amp; Fitness on watchOS, and throws PermissionException when it's denied. The app declares it
/// in its project:
/// <code>
/// &lt;WatchiousUsageDescription Include="Motion" Text="Why the app needs it." /&gt;
/// </code>
/// Wear OS doesn't ask for this. ReadingChanged is raised on the platform's thread; a page updates itself through InvokeAsync.
/// </remarks>
public interface IAltimeter
{
    /// <summary>Whether the watch has the sensor.</summary>
    bool IsSupported { get; }

    /// <summary>Whether the sensor is on.</summary>
    bool IsMonitoring { get; }

    /// <summary>Turns the sensor on. The height where the watch is now becomes 0.</summary>
    /// <returns>A task that ends once the user has allowed it and the sensor is on.</returns>
    /// <exception cref="FeatureNotSupportedException">IsSupported is false.</exception>
    /// <exception cref="InvalidOperationException">The sensor is already on.</exception>
    /// <exception cref="PermissionException">The user doesn't allow it.</exception>
    Task StartAsync();

    /// <summary>Turns the sensor off.</summary>
    void Stop();

    /// <summary>A new reading, about every second on Wear OS and every few seconds on an Apple Watch, on the platform's thread.</summary>
    event EventHandler<AltimeterChangedEventArgs>? ReadingChanged;
}

/// <summary>What the altimeter measured, in metres.</summary>
/// <remarks>
/// The weather changes the air pressure too, so RelativeAltitude suits a flight of stairs or a climb better than a whole day.
/// </remarks>
/// <param name="RelativeAltitude">How much higher the watch is than at the start, below 0 when it is lower.</param>
public readonly record struct AltimeterData(double RelativeAltitude)
{
    /// <summary>The height above sea level, or null while the watch doesn't know it.</summary>
    /// <remarks>
    /// Always null on Wear OS, where the air pressure alone doesn't tell it. There Location.Altitude of IGeolocation has it, when the
    /// position comes from the GPS.
    /// </remarks>
    public double? Altitude { get; init; }

    /// <summary>How far the true Altitude may be away, or null without one.</summary>
    public double? Accuracy { get; init; }
}

/// <summary>What IAltimeter.ReadingChanged tells.</summary>
/// <param name="reading">What the altimeter measured.</param>
public sealed class AltimeterChangedEventArgs(AltimeterData reading) : EventArgs
{
    /// <summary>What the altimeter measured.</summary>
    public AltimeterData Reading { get; } = reading;
}
