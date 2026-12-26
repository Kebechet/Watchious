using System.Numerics;
using Watchious.Essentials;

namespace Watchious.Preview;

// Simulated, or in live mode the watch's own. The feature is its name there (LiveWatch).
internal abstract class PreviewSensor(PreviewWatch watch, SimulatedMovement movement, TimeProvider clock, string feature) : IDisposable
{
    private readonly Lock _lock = new();
    private SwitchedSource? _source;

    public virtual bool IsSupported => watch.Find(feature) != FeatureSource.Missing;

    public bool IsMonitoring => _source is not null;

    protected PreviewPlatform Platform => watch.Platform;

    public void Start(SensorSpeed sensorSpeed)
    {
        if (!IsSupported)
        {
            throw new FeatureNotSupportedException($"The watch has no sensor for this ({feature}), or the app's project lacks the usage description that it needs.");
        }

        lock (_lock)
        {
            if (_source is not null)
            {
                throw new InvalidOperationException("The sensor is already monitoring; call Stop first.");
            }

            _source = new SwitchedSource(watch, () => watch.Find(feature) switch
            {
                FeatureSource.Watch => watch.Live!.ReadSensor(feature, sensorSpeed, Report),
                FeatureSource.Simulated => new PreviewTicker(clock, Interval(sensorSpeed), () => Report(movement.Read())),
                _ => null,
            });
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            _source?.Dispose();
            _source = null;
        }
    }

    public void Dispose()
    {
        Stop();
    }

    protected abstract void Report(Movement movement);

    // The watch's own numbers.
    protected abstract void Report(double[] values);

    protected static Vector3 ToVector(double[] values)
    {
        return new Vector3((float)values[0], (float)values[1], (float)values[2]);
    }

    // About as often as SensorSpeed says.
    private static TimeSpan Interval(SensorSpeed speed)
    {
        return TimeSpan.FromMilliseconds(speed switch
        {
            SensorSpeed.UI => 60,
            SensorSpeed.Game => 20,
            SensorSpeed.Fastest => 10,
            _ => 200,
        });
    }
}

internal sealed class PreviewAccelerometer(PreviewWatch watch, SimulatedMovement movement, WatchEvents events, TimeProvider clock) : PreviewSensor(watch, movement, clock, "Accelerometer"), IAccelerometer
{
    public event EventHandler<AccelerometerChangedEventArgs>? ReadingChanged;

    protected override void Report(Movement movement)
    {
        Raise(new AccelerometerData(SimulatedWrist.Acceleration(movement)));
    }

    protected override void Report(double[] values)
    {
        Raise(new AccelerometerData(ToVector(values)));
    }

    private void Raise(AccelerometerData data)
    {
        events.Raise(ReadingChanged, this, new AccelerometerChangedEventArgs(data));
    }
}

internal sealed class PreviewGyroscope(PreviewWatch watch, SimulatedMovement movement, WatchEvents events, TimeProvider clock) : PreviewSensor(watch, movement, clock, "Gyroscope"), IGyroscope
{
    public event EventHandler<GyroscopeChangedEventArgs>? ReadingChanged;

    protected override void Report(Movement movement)
    {
        Raise(new GyroscopeData(SimulatedWrist.AngularVelocity(movement)));
    }

    protected override void Report(double[] values)
    {
        Raise(new GyroscopeData(ToVector(values)));
    }

    private void Raise(GyroscopeData data)
    {
        events.Raise(ReadingChanged, this, new GyroscopeChangedEventArgs(data));
    }
}

internal sealed class PreviewMagnetometer(PreviewWatch watch, SimulatedMovement movement, WatchEvents events, TimeProvider clock)
    : PreviewSensor(watch, movement, clock, "Magnetometer"), IMagnetometer
{
    public event EventHandler<MagnetometerChangedEventArgs>? ReadingChanged;

    public override bool IsSupported => Platform == PreviewPlatform.WearOS && base.IsSupported;

    protected override void Report(Movement movement)
    {
        Raise(new MagnetometerData(SimulatedWrist.Magnetism(movement)));
    }

    protected override void Report(double[] values)
    {
        Raise(new MagnetometerData(ToVector(values)));
    }

    private void Raise(MagnetometerData data)
    {
        events.Raise(ReadingChanged, this, new MagnetometerChangedEventArgs(data));
    }
}

internal sealed class PreviewCompass(PreviewWatch watch, SimulatedMovement movement, WatchEvents events, TimeProvider clock) : PreviewSensor(watch, movement, clock, "Compass"), ICompass
{
    public event EventHandler<CompassChangedEventArgs>? ReadingChanged;

    protected override void Report(Movement movement)
    {
        Raise(new CompassData(movement.Position.Course));
    }

    protected override void Report(double[] values)
    {
        Raise(new CompassData(values[0]));
    }

    private void Raise(CompassData data)
    {
        events.Raise(ReadingChanged, this, new CompassChangedEventArgs(data));
    }
}

internal sealed class PreviewBarometer(PreviewWatch watch, SimulatedMovement movement, WatchEvents events, TimeProvider clock) : PreviewSensor(watch, movement, clock, "Barometer"), IBarometer
{
    public event EventHandler<BarometerChangedEventArgs>? ReadingChanged;

    protected override void Report(Movement movement)
    {
        Raise(new BarometerData(SimulatedWrist.Pressure(movement)));
    }

    protected override void Report(double[] values)
    {
        Raise(new BarometerData(values[0]));
    }

    private void Raise(BarometerData data)
    {
        events.Raise(ReadingChanged, this, new BarometerChangedEventArgs(data));
    }
}

internal sealed class PreviewOrientationSensor(PreviewWatch watch, SimulatedMovement movement, WatchEvents events, TimeProvider clock)
    : PreviewSensor(watch, movement, clock, "OrientationSensor"), IOrientationSensor
{
    public event EventHandler<OrientationSensorChangedEventArgs>? ReadingChanged;

    protected override void Report(Movement movement)
    {
        Raise(new OrientationSensorData(SimulatedWrist.Orientation(movement)));
    }

    protected override void Report(double[] values)
    {
        Raise(new OrientationSensorData(new Quaternion((float)values[0], (float)values[1], (float)values[2], (float)values[3])));
    }

    private void Raise(OrientationSensorData data)
    {
        events.Raise(ReadingChanged, this, new OrientationSensorChangedEventArgs(data));
    }
}

internal sealed class PreviewPedometer(
    PreviewWatch watch, SimulatedMovement movement, IPermissions permissions, WatchEvents events, TimeProvider clock) : IPedometer, IDisposable
{
    private const string Feature = "Pedometer";

    private readonly Lock _lock = new();
    private SwitchedSource? _source;
    private long _count;

    public event EventHandler<PedometerChangedEventArgs>? ReadingChanged;

    public bool IsSupported => watch.Find(Feature) != FeatureSource.Missing;

    public bool IsMonitoring => _source is not null;

    public async Task StartAsync()
    {
        if (!IsSupported)
        {
            throw new FeatureNotSupportedException("The watch has no step counter, or the app's project lacks the usage description that it needs.");
        }

        ThrowIfMonitoring();
        await permissions.EnsureAllowedAsync<Permissions.Motion>("The user didn't allow physical activity.");
        lock (_lock)
        {
            ThrowIfMonitoring();
            _count = 0;
            _source = new SwitchedSource(watch, CountOn);
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            _source?.Dispose();
            _source = null;
        }
    }

    public void Dispose()
    {
        Stop();
    }

    private void ThrowIfMonitoring()
    {
        if (IsMonitoring)
        {
            throw new InvalidOperationException("The pedometer is already monitoring; call Stop first.");
        }
    }

    // Each source counts from its own start.
    private IDisposable? CountOn()
    {
        var countBefore = _count;
        switch (watch.Find(Feature))
        {
            case FeatureSource.Watch:
                return watch.Live!.ReadSensor(Feature, SensorSpeed.Default, values => Report(countBefore + (long)values[0]));
            case FeatureSource.Simulated:
                var stepsBefore = (long)movement.Read().Steps;
                return new PreviewTicker(clock, TimeSpan.FromSeconds(1), () => Report(countBefore + (long)movement.Read().Steps - stepsBefore));
            default:
                return null;
        }
    }

    private void Report(long count)
    {
        if (count != _count)
        {
            _count = count;
            events.Raise(ReadingChanged, this, new PedometerChangedEventArgs(new PedometerData(count)));
        }
    }
}
