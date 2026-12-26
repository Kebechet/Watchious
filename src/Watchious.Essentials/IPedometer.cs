namespace Watchious.Essentials;

/// <summary>
/// The steps the watch counts while monitoring (MAUI has no pedometer): CMPedometer on watchOS, the step counter sensor on Wear
/// OS.
/// </summary>
/// <remarks>
/// StartAsync asks for the permission on first use, Motion &amp; Fitness on watchOS and physical activity on Wear OS, and
/// throws PermissionException when it's denied. The app declares it in its project:
/// <code>
/// &lt;WatchiousUsageDescription Include="Motion" Text="Why the app needs it." /&gt;
/// </code>
/// ReadingChanged then reports the steps since the start whenever the count changes, on the platform's thread.
/// </remarks>
public interface IPedometer
{
    /// <summary>Whether the watch counts steps for its apps.</summary>
    bool IsSupported { get; }

    /// <summary>Whether the pedometer is counting.</summary>
    bool IsMonitoring { get; }

    /// <summary>Starts to count.</summary>
    /// <returns>A task that ends once the user has allowed it and the pedometer counts.</returns>
    /// <exception cref="PermissionException">The user doesn't allow it.</exception>
    Task StartAsync();

    /// <summary>Stops counting.</summary>
    void Stop();

    /// <summary>The user has walked: the steps since the start, on the platform's thread.</summary>
    event EventHandler<PedometerChangedEventArgs>? ReadingChanged;
}

/// <summary>What the pedometer counted.</summary>
/// <param name="NumberOfSteps">The steps since the start.</param>
public readonly record struct PedometerData(long NumberOfSteps);

/// <summary>What IPedometer.ReadingChanged tells.</summary>
/// <param name="reading">The steps since the start.</param>
public sealed class PedometerChangedEventArgs(PedometerData reading) : EventArgs
{
    /// <summary>The steps since the start.</summary>
    public PedometerData Reading { get; } = reading;
}
