using Watchious.Essentials;

namespace Watchious.Preview;

internal abstract class PreviewSensor(SimulatedMovement movement, TimeProvider clock) : IDisposable
{
    private readonly Lock _lock = new();
    private PreviewTicker? _ticker;

    public virtual bool IsSupported => true;

    public bool IsMonitoring => _ticker is not null;

    public void Start(SensorSpeed sensorSpeed)
    {
        if (!IsSupported)
        {
            throw new FeatureNotSupportedException("Apple Watch apps can't read this sensor.");
        }

        lock (_lock)
        {
            if (_ticker is not null)
            {
                throw new InvalidOperationException("The sensor is already monitoring; call Stop first.");
            }

            _ticker = new PreviewTicker(clock, Interval(sensorSpeed), () => Report(movement.Read()));
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            _ticker?.Dispose();
            _ticker = null;
        }
    }

    public void Dispose()
    {
        Stop();
    }

    protected abstract void Report(Movement movement);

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

internal sealed class PreviewAccelerometer(SimulatedMovement movement, WatchEvents events, TimeProvider clock) : PreviewSensor(movement, clock), IAccelerometer
{
    public event EventHandler<AccelerometerChangedEventArgs>? ReadingChanged;

    protected override void Report(Movement movement)
    {
        events.Raise(ReadingChanged, this, new AccelerometerChangedEventArgs(new AccelerometerData(SimulatedWrist.Acceleration(movement))));
    }
}

internal sealed class PreviewGyroscope(SimulatedMovement movement, WatchEvents events, TimeProvider clock) : PreviewSensor(movement, clock), IGyroscope
{
    public event EventHandler<GyroscopeChangedEventArgs>? ReadingChanged;

    protected override void Report(Movement movement)
    {
        events.Raise(ReadingChanged, this, new GyroscopeChangedEventArgs(new GyroscopeData(SimulatedWrist.AngularVelocity(movement))));
    }
}

internal sealed class PreviewMagnetometer(PreviewWatch watch, SimulatedMovement movement, WatchEvents events, TimeProvider clock)
    : PreviewSensor(movement, clock), IMagnetometer
{
    public event EventHandler<MagnetometerChangedEventArgs>? ReadingChanged;

    public override bool IsSupported => watch.Platform == PreviewPlatform.WearOS;

    protected override void Report(Movement movement)
    {
        events.Raise(ReadingChanged, this, new MagnetometerChangedEventArgs(new MagnetometerData(SimulatedWrist.Magnetism(movement))));
    }
}

internal sealed class PreviewCompass(SimulatedMovement movement, WatchEvents events, TimeProvider clock) : PreviewSensor(movement, clock), ICompass
{
    public event EventHandler<CompassChangedEventArgs>? ReadingChanged;

    protected override void Report(Movement movement)
    {
        events.Raise(ReadingChanged, this, new CompassChangedEventArgs(new CompassData(movement.Position.Course)));
    }
}

internal sealed class PreviewBarometer(SimulatedMovement movement, WatchEvents events, TimeProvider clock) : PreviewSensor(movement, clock), IBarometer
{
    public event EventHandler<BarometerChangedEventArgs>? ReadingChanged;

    protected override void Report(Movement movement)
    {
        events.Raise(ReadingChanged, this, new BarometerChangedEventArgs(new BarometerData(SimulatedWrist.Pressure(movement))));
    }
}

internal sealed class PreviewOrientationSensor(SimulatedMovement movement, WatchEvents events, TimeProvider clock)
    : PreviewSensor(movement, clock), IOrientationSensor
{
    public event EventHandler<OrientationSensorChangedEventArgs>? ReadingChanged;

    protected override void Report(Movement movement)
    {
        events.Raise(ReadingChanged, this, new OrientationSensorChangedEventArgs(new OrientationSensorData(SimulatedWrist.Orientation(movement))));
    }
}

internal sealed class PreviewPedometer(SimulatedMovement movement, IPermissions permissions, WatchEvents events, TimeProvider clock) : IPedometer, IDisposable
{
    private readonly Lock _lock = new();
    private PreviewTicker? _ticker;
    private long _firstCount;
    private long _count;

    public event EventHandler<PedometerChangedEventArgs>? ReadingChanged;

    public bool IsSupported => true;

    public bool IsMonitoring => _ticker is not null;

    public async Task StartAsync()
    {
        ThrowIfMonitoring();
        await permissions.EnsureAllowedAsync<Permissions.Motion>("The user didn't allow physical activity.");
        lock (_lock)
        {
            ThrowIfMonitoring();
            _firstCount = (long)movement.Read().Steps;
            _count = 0;
            _ticker = new PreviewTicker(clock, TimeSpan.FromSeconds(1), Report);
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            _ticker?.Dispose();
            _ticker = null;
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

    private void Report()
    {
        var count = (long)movement.Read().Steps - _firstCount;
        if (count != _count)
        {
            _count = count;
            events.Raise(ReadingChanged, this, new PedometerChangedEventArgs(new PedometerData(count)));
        }
    }
}
