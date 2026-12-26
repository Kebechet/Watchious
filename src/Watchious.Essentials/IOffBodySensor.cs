namespace Watchious.Essentials;

/// <summary>
/// Whether the watch is on the wrist, on Wear OS. An Apple Watch doesn't tell its apps, so IsSupported is false there.
/// </summary>
public interface IOffBodySensor
{
    /// <summary>Whether the watch has the sensor and tells its apps.</summary>
    bool IsSupported { get; }

    /// <summary>Whether the sensor is on.</summary>
    bool IsMonitoring { get; }

    /// <summary>Turns the sensor on. ReadingChanged then says whether the watch is worn, and again after each change.</summary>
    void Start();

    /// <summary>Turns the sensor off.</summary>
    void Stop();

    /// <summary>
    /// The user has put the watch on or taken it off. Raised on the platform's thread; a page updates itself through
    /// InvokeAsync.
    /// </summary>
    event EventHandler<OffBodyChangedEventArgs>? ReadingChanged;
}

/// <summary>What the sensor found.</summary>
/// <param name="IsWorn">Whether the watch is on the wrist.</param>
public readonly record struct OffBodyData(bool IsWorn);

/// <summary>What IOffBodySensor.ReadingChanged tells.</summary>
/// <param name="reading">What the sensor found.</param>
public sealed class OffBodyChangedEventArgs(OffBodyData reading) : EventArgs
{
    /// <summary>What the sensor found.</summary>
    public OffBodyData Reading { get; } = reading;
}
