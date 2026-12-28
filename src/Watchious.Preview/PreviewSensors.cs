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
        Raise(new AccelerometerData(SensorNumbers.ToVector(values)));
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
        Raise(new GyroscopeData(SensorNumbers.ToVector(values)));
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
        Raise(new MagnetometerData(SensorNumbers.ToVector(values)));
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

internal sealed class PreviewDeviceMotion(PreviewWatch watch, SimulatedMovement movement, WatchEvents events, TimeProvider clock)
    : PreviewSensor(watch, movement, clock, "DeviceMotion"), IDeviceMotion
{
    public event EventHandler<DeviceMotionChangedEventArgs>? ReadingChanged;

    protected override void Report(Movement movement)
    {
        Raise(SimulatedWrist.Motion(movement));
    }

    protected override void Report(double[] values)
    {
        Raise(SensorNumbers.ToDeviceMotion(values));
    }

    private void Raise(DeviceMotionData data)
    {
        events.Raise(ReadingChanged, this, new DeviceMotionChangedEventArgs(data));
    }
}

// One that counts from its start, and asks for the permission there when the watch does.
internal abstract class PreviewCounter<TData>(PreviewWatch watch, IPermissions permissions, string feature) : IDisposable
    where TData : struct
{
    private readonly Lock _lock = new();
    private SwitchedSource? _source;
    private TData _latest;

    public bool IsSupported => Source != FeatureSource.Missing;

    public bool IsMonitoring => _source is not null;

    protected bool IsAppleWatch => watch.Platform == PreviewPlatform.watchOS;

    protected FeatureSource Source => watch.Find(feature);

    protected abstract bool NeedsPermission { get; }

    public async Task StartAsync()
    {
        if (!IsSupported)
        {
            throw new FeatureNotSupportedException($"The watch has no sensor for this ({feature}), or the app's project lacks the usage description that it needs.");
        }

        ThrowIfMonitoring();
        if (NeedsPermission)
        {
            await permissions.EnsureAllowedAsync<Permissions.Motion>("The user didn't allow physical activity.");
        }

        lock (_lock)
        {
            ThrowIfMonitoring();
            _latest = default;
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

    // Until it is disposed.
    protected abstract IDisposable Simulate(Action<TData> report);

    // The watch's own numbers, from one start on.
    protected abstract Func<double[], TData?> CreateReader();

    // Each source counts from its own start.
    protected abstract TData Add(TData before, TData reading);

    protected abstract bool IsNews(TData latest, TData data);

    protected abstract void Raise(TData data);

    private void ThrowIfMonitoring()
    {
        if (IsMonitoring)
        {
            throw new InvalidOperationException("The sensor is already monitoring; call Stop first.");
        }
    }

    private IDisposable? CountOn()
    {
        var before = _latest;
        switch (Source)
        {
            case FeatureSource.Watch:
                var read = CreateReader();
                return watch.Live!.ReadSensor(feature, SensorSpeed.Default, values => Report(before, read(values)));
            case FeatureSource.Simulated:
                return Simulate(reading => Report(before, reading));
            default:
                return null;
        }
    }

    private void Report(TData before, TData? reading)
    {
        if (reading is null)
        {
            return;
        }

        var data = Add(before, reading.Value);
        if (IsNews(_latest, data))
        {
            _latest = data;
            Raise(data);
        }
    }
}

internal sealed class PreviewPedometer(
    PreviewWatch watch, SimulatedMovement movement, IPermissions permissions, WatchEvents events, TimeProvider clock)
    : PreviewCounter<PedometerData>(watch, permissions, Feature), IPedometer
{
    private const string Feature = "Pedometer";

    private readonly PreviewWatch _watch = watch;

    public event EventHandler<PedometerChangedEventArgs>? ReadingChanged;

    public IReadOnlyCollection<PedometerMetric> Metrics => Source switch
    {
        FeatureSource.Missing => [],
        _ when !IsAppleWatch => [PedometerMetric.Steps],
        FeatureSource.Watch => [.. Enum.GetValues<PedometerMetric>().Where(metric => _watch.Live!.Has($"{Feature}.{metric}"))],
        _ => Enum.GetValues<PedometerMetric>(),
    };

    protected override bool NeedsPermission => true;

    protected override IDisposable Simulate(Action<PedometerData> report)
    {
        var walk = new SimulatedWalk(movement);
        return new PreviewTicker(clock, TimeSpan.FromSeconds(1), () =>
        {
            var data = walk.Read();
            report(IsAppleWatch ? data : new PedometerData(data.NumberOfSteps));
        });
    }

    protected override Func<double[], PedometerData?> CreateReader()
    {
        return values => IsAppleWatch ? SensorNumbers.ToPedometer(values) : new PedometerData((long)values[0]);
    }

    protected override PedometerData Add(PedometerData before, PedometerData reading)
    {
        return reading with
        {
            NumberOfSteps = before.NumberOfSteps + reading.NumberOfSteps,
            Distance = (before.Distance ?? 0) + reading.Distance,
            FloorsAscended = (before.FloorsAscended ?? 0) + reading.FloorsAscended,
            FloorsDescended = (before.FloorsDescended ?? 0) + reading.FloorsDescended,
        };
    }

    protected override bool IsNews(PedometerData latest, PedometerData data)
    {
        return data != latest;
    }

    protected override void Raise(PedometerData data)
    {
        events.Raise(ReadingChanged, this, new PedometerChangedEventArgs(data));
    }
}

internal sealed class PreviewAltimeter(
    PreviewWatch watch, SimulatedMovement movement, IPermissions permissions, WatchEvents events, TimeProvider clock)
    : PreviewCounter<AltimeterData>(watch, permissions, "Altimeter"), IAltimeter
{
    // In metres.
    private const double Accuracy = 3;

    public event EventHandler<AltimeterChangedEventArgs>? ReadingChanged;

    protected override bool NeedsPermission => IsAppleWatch;

    protected override IDisposable Simulate(Action<AltimeterData> report)
    {
        var start = ReadAltitude();
        return new PreviewTicker(clock, TimeSpan.FromSeconds(1), () =>
        {
            var altitude = ReadAltitude();
            report(new AltimeterData(altitude - start)
            {
                Altitude = IsAppleWatch ? altitude : null,
                Accuracy = IsAppleWatch ? Accuracy : null,
            });
        });
    }

    // A Wear OS watch's number is the air pressure.
    protected override Func<double[], AltimeterData?> CreateReader()
    {
        if (IsAppleWatch)
        {
            return values => SensorNumbers.ToAltimeter(values);
        }

        var altitude = new PressureAltitude(clock);
        return values =>
        {
            var height = altitude.Add(values[0]);
            return height is null ? null : new AltimeterData(height.Value);
        };
    }

    protected override AltimeterData Add(AltimeterData before, AltimeterData reading)
    {
        return reading with { RelativeAltitude = before.RelativeAltitude + reading.RelativeAltitude };
    }

    protected override bool IsNews(AltimeterData latest, AltimeterData data)
    {
        return true;
    }

    protected override void Raise(AltimeterData data)
    {
        events.Raise(ReadingChanged, this, new AltimeterChangedEventArgs(data));
    }

    private double ReadAltitude()
    {
        return movement.Read().Position.Point.Altitude;
    }
}
