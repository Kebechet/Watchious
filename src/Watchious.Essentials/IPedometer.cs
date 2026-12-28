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
/// ReadingChanged then reports the steps since the start whenever the count changes, on the platform's thread. An Apple Watch tells more of
/// the walk than its steps: Metrics says what.
/// </remarks>
public interface IPedometer
{
    /// <summary>Whether the watch counts steps for its apps.</summary>
    bool IsSupported { get; }

    /// <summary>What the watch tells of a walk. Only the steps on Wear OS.</summary>
    /// <remarks>Empty when IsSupported is false. A value of PedometerData that isn't among them is always null.</remarks>
    IReadOnlyCollection<PedometerMetric> Metrics { get; }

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

/// <summary>What a watch can tell of a walk.</summary>
public enum PedometerMetric
{
    /// <summary>PedometerData.NumberOfSteps.</summary>
    Steps,

    /// <summary>PedometerData.Distance.</summary>
    Distance,

    /// <summary>PedometerData.FloorsAscended and FloorsDescended.</summary>
    Floors,

    /// <summary>PedometerData.Cadence.</summary>
    Cadence,

    /// <summary>PedometerData.Speed and AverageSpeed, and the paces.</summary>
    Speed,
}

/// <summary>What the pedometer counted.</summary>
/// <remarks>All but the steps are null on Wear OS, and on an Apple Watch until it knows them.</remarks>
/// <param name="NumberOfSteps">The steps since the start.</param>
public readonly record struct PedometerData(long NumberOfSteps)
{
    /// <summary>How far the user has walked and run since the start, in metres.</summary>
    public double? Distance { get; init; }

    /// <summary>The floors that the user has climbed on stairs since the start.</summary>
    public int? FloorsAscended { get; init; }

    /// <summary>The floors that the user has gone down on stairs since the start.</summary>
    public int? FloorsDescended { get; init; }

    /// <summary>How fast the user steps now, in steps per minute.</summary>
    public double? Cadence { get; init; }

    /// <summary>How fast the user is now, in metres per second.</summary>
    public double? Speed { get; init; }

    /// <summary>How fast the user has been since the start, in metres per second, without the time in which they stood still.</summary>
    public double? AverageSpeed { get; init; }

    /// <summary>Speed as the time for a kilometer.</summary>
    public TimeSpan? PacePerKilometer => ToPace(Speed);

    /// <summary>AverageSpeed as the time for a kilometer.</summary>
    public TimeSpan? AveragePacePerKilometer => ToPace(AverageSpeed);

    private static TimeSpan? ToPace(double? speed)
    {
        return speed > 0 ? TimeSpan.FromSeconds(1000 / speed.Value) : null;
    }
}

/// <summary>What IPedometer.ReadingChanged tells.</summary>
/// <param name="reading">The steps since the start.</param>
public sealed class PedometerChangedEventArgs(PedometerData reading) : EventArgs
{
    /// <summary>The steps since the start.</summary>
    public PedometerData Reading { get; } = reading;
}
