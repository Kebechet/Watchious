using System.Numerics;
using Watchious.Essentials;

namespace Watchious.Hosts.watchOS.Essentials;

// The host's sensor kinds (platforms/watchOS/Host/Sensors.swift).
internal enum WatchOSSensorKind
{
    Accelerometer = 0,
    Gyroscope = 1,
    Magnetometer = 2,
    Compass = 3,
    Barometer = 4,
    Orientation = 5,
    Pedometer = 6,
    Altimeter = 7,
    DeviceMotion = 8,
}

internal interface IWatchOSSensor
{
    void OnNativeReading(double[] values);
}

// One Core Motion (or heading) stream, on while monitoring; each reading's numbers become the sensor's data.
internal sealed class WatchOSSensor<TData>(WatchOSSensorKind kind, string name, Func<double[], TData> read, Action<TData> received)
    : IWatchOSSensor, IDisposable
{
    private const int Supported = 1;
    private const int LeftOut = 2;

    private readonly Lock _lock = new();

    public bool IsSupported => WatchOSNative.SensorIsSupported((int)kind) == Supported;

    public bool IsMonitoring { get; private set; }

    // Core Motion asks for Motion & Fitness on the first use. This asks before and waits for the answer, so that a refusal throws instead
    // of starting a sensor that never tells anything.
    public async Task StartWithMotionDataAsync(IPermissions permissions)
    {
        EnsureAvailable();
        ThrowIfMonitoring();
        await permissions.EnsureAllowedAsync<Permissions.Motion>(
            "Motion & Fitness isn't allowed for this app; the user can allow it in the watch's Settings, under Privacy & Security.");
        Start(SensorSpeed.Default);
    }

    // Throws what Start would when the watch has no such sensor, or the host was built without it.
    private void EnsureAvailable()
    {
        var support = WatchOSNative.SensorIsSupported((int)kind);
        if (support == LeftOut)
        {
            throw LeftOutException();
        }

        if (support != Supported)
        {
            throw new FeatureNotSupportedException($"This watch has no {name}.");
        }
    }

    public void Start(SensorSpeed sensorSpeed)
    {
        lock (_lock)
        {
            EnsureAvailable();
            ThrowIfMonitoring();

            var interval = sensorSpeed switch
            {
                SensorSpeed.UI => 0.06,
                SensorSpeed.Game => 0.02,
                SensorSpeed.Fastest => 0.01,
                _ => 0.2,
            };
            WatchOSCallbacks.SetSensor(kind, this);
            var result = WatchOSNative.SensorStart((int)kind, interval);
            if (result == LeftOut)
            {
                throw LeftOutException();
            }

            IsMonitoring = true;
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            if (!IsMonitoring)
            {
                return;
            }

            WatchOSNative.SensorStop((int)kind);
            IsMonitoring = false;
        }
    }

    public void OnNativeReading(double[] values)
    {
        if (IsMonitoring)
        {
            received(read(values));
        }
    }

    public void Dispose()
    {
        Stop();
        WatchOSCallbacks.RemoveSensor(kind, this);
    }

    private void ThrowIfMonitoring()
    {
        if (IsMonitoring)
        {
            throw new InvalidOperationException($"The {name} is already monitoring; call Stop first.");
        }
    }

    // The host leaves out the code of a sensor whose usage description the app's Info.plist lacks (Sensors.swift).
    private FeatureNotSupportedException LeftOutException()
    {
        var usage = kind == WatchOSSensorKind.Compass ? "Location" : "Motion";
        return new FeatureNotSupportedException($"The {name} is left out of this app: its project has no <WatchiousUsageDescription Include=\"{usage}\" Text=\"...\" />, which watchOS (and App Store Connect) require of an app that uses it.");
    }
}

internal sealed class WatchOSAccelerometer : IAccelerometer, IDisposable
{
    private readonly WatchOSSensor<AccelerometerData> _sensor;
    private readonly WatchEvents _events;

    public WatchOSAccelerometer(WatchEvents events)
    {
        _events = events;
        _sensor = new(WatchOSSensorKind.Accelerometer, "accelerometer", Read, OnReading);
    }

    public event EventHandler<AccelerometerChangedEventArgs>? ReadingChanged;

    public bool IsSupported => _sensor.IsSupported;

    public bool IsMonitoring => _sensor.IsMonitoring;

    public void Start(SensorSpeed sensorSpeed)
    {
        _sensor.Start(sensorSpeed);
    }

    public void Stop()
    {
        _sensor.Stop();
    }

    public void Dispose()
    {
        _sensor.Dispose();
    }

    private static AccelerometerData Read(double[] values)
    {
        return new AccelerometerData(SensorNumbers.ToVector(values));
    }

    private void OnReading(AccelerometerData data)
    {
        _events.Raise(ReadingChanged, this, new AccelerometerChangedEventArgs(data));
    }
}

internal sealed class WatchOSGyroscope : IGyroscope, IDisposable
{
    private readonly WatchOSSensor<GyroscopeData> _sensor;
    private readonly WatchEvents _events;

    public WatchOSGyroscope(WatchEvents events)
    {
        _events = events;
        _sensor = new(WatchOSSensorKind.Gyroscope, "gyroscope", Read, OnReading);
    }

    public event EventHandler<GyroscopeChangedEventArgs>? ReadingChanged;

    public bool IsSupported => _sensor.IsSupported;

    public bool IsMonitoring => _sensor.IsMonitoring;

    public void Start(SensorSpeed sensorSpeed)
    {
        _sensor.Start(sensorSpeed);
    }

    public void Stop()
    {
        _sensor.Stop();
    }

    public void Dispose()
    {
        _sensor.Dispose();
    }

    private static GyroscopeData Read(double[] values)
    {
        return new GyroscopeData(SensorNumbers.ToVector(values));
    }

    private void OnReading(GyroscopeData data)
    {
        _events.Raise(ReadingChanged, this, new GyroscopeChangedEventArgs(data));
    }
}

internal sealed class WatchOSMagnetometer : IMagnetometer, IDisposable
{
    private readonly WatchOSSensor<MagnetometerData> _sensor;
    private readonly WatchEvents _events;

    public WatchOSMagnetometer(WatchEvents events)
    {
        _events = events;
        _sensor = new(WatchOSSensorKind.Magnetometer, "magnetometer", Read, OnReading);
    }

    public event EventHandler<MagnetometerChangedEventArgs>? ReadingChanged;

    public bool IsSupported => _sensor.IsSupported;

    public bool IsMonitoring => _sensor.IsMonitoring;

    public void Start(SensorSpeed sensorSpeed)
    {
        _sensor.Start(sensorSpeed);
    }

    public void Stop()
    {
        _sensor.Stop();
    }

    public void Dispose()
    {
        _sensor.Dispose();
    }

    private static MagnetometerData Read(double[] values)
    {
        return new MagnetometerData(SensorNumbers.ToVector(values));
    }

    private void OnReading(MagnetometerData data)
    {
        _events.Raise(ReadingChanged, this, new MagnetometerChangedEventArgs(data));
    }
}

internal sealed class WatchOSCompass : ICompass, IDisposable
{
    private readonly WatchOSSensor<CompassData> _sensor;
    private readonly WatchEvents _events;

    public WatchOSCompass(WatchEvents events)
    {
        _events = events;
        _sensor = new(WatchOSSensorKind.Compass, "compass", Read, OnReading);
    }

    public event EventHandler<CompassChangedEventArgs>? ReadingChanged;

    public bool IsSupported => _sensor.IsSupported;

    public bool IsMonitoring => _sensor.IsMonitoring;

    public void Start(SensorSpeed sensorSpeed)
    {
        _sensor.Start(sensorSpeed);
    }

    public void Stop()
    {
        _sensor.Stop();
    }

    public void Dispose()
    {
        _sensor.Dispose();
    }

    private static CompassData Read(double[] values)
    {
        return new CompassData(values[0]);
    }

    private void OnReading(CompassData data)
    {
        _events.Raise(ReadingChanged, this, new CompassChangedEventArgs(data));
    }
}

internal sealed class WatchOSBarometer : IBarometer, IDisposable
{
    private readonly WatchOSSensor<BarometerData> _sensor;
    private readonly WatchEvents _events;

    public WatchOSBarometer(WatchEvents events)
    {
        _events = events;
        _sensor = new(WatchOSSensorKind.Barometer, "barometer", Read, OnReading);
    }

    public event EventHandler<BarometerChangedEventArgs>? ReadingChanged;

    public bool IsSupported => _sensor.IsSupported;

    public bool IsMonitoring => _sensor.IsMonitoring;

    public void Start(SensorSpeed sensorSpeed)
    {
        _sensor.Start(sensorSpeed);
    }

    public void Stop()
    {
        _sensor.Stop();
    }

    public void Dispose()
    {
        _sensor.Dispose();
    }

    private static BarometerData Read(double[] values)
    {
        return new BarometerData(values[0]);
    }

    private void OnReading(BarometerData data)
    {
        _events.Raise(ReadingChanged, this, new BarometerChangedEventArgs(data));
    }
}

internal sealed class WatchOSOrientationSensor : IOrientationSensor, IDisposable
{
    private readonly WatchOSSensor<OrientationSensorData> _sensor;
    private readonly WatchEvents _events;

    public WatchOSOrientationSensor(WatchEvents events)
    {
        _events = events;
        _sensor = new(WatchOSSensorKind.Orientation, "orientation sensor", Read, OnReading);
    }

    public event EventHandler<OrientationSensorChangedEventArgs>? ReadingChanged;

    public bool IsSupported => _sensor.IsSupported;

    public bool IsMonitoring => _sensor.IsMonitoring;

    public void Start(SensorSpeed sensorSpeed)
    {
        _sensor.Start(sensorSpeed);
    }

    public void Stop()
    {
        _sensor.Stop();
    }

    public void Dispose()
    {
        _sensor.Dispose();
    }

    private static OrientationSensorData Read(double[] values)
    {
        return new OrientationSensorData(new Quaternion((float)values[0], (float)values[1], (float)values[2], (float)values[3]));
    }

    private void OnReading(OrientationSensorData data)
    {
        _events.Raise(ReadingChanged, this, new OrientationSensorChangedEventArgs(data));
    }
}

internal sealed class WatchOSDeviceMotion : IDeviceMotion, IDisposable
{
    private readonly WatchOSSensor<DeviceMotionData> _sensor;
    private readonly WatchEvents _events;

    public WatchOSDeviceMotion(WatchEvents events)
    {
        _events = events;
        _sensor = new(WatchOSSensorKind.DeviceMotion, "sensor for gravity and the user's movement", SensorNumbers.ToDeviceMotion, OnReading);
    }

    public event EventHandler<DeviceMotionChangedEventArgs>? ReadingChanged;

    public bool IsSupported => _sensor.IsSupported;

    public bool IsMonitoring => _sensor.IsMonitoring;

    public void Start(SensorSpeed sensorSpeed)
    {
        _sensor.Start(sensorSpeed);
    }

    public void Stop()
    {
        _sensor.Stop();
    }

    public void Dispose()
    {
        _sensor.Dispose();
    }

    private void OnReading(DeviceMotionData data)
    {
        _events.Raise(ReadingChanged, this, new DeviceMotionChangedEventArgs(data));
    }
}

internal sealed class WatchOSAltimeter : IAltimeter, IDisposable
{
    private readonly WatchOSSensor<AltimeterData> _sensor;
    private readonly IPermissions _permissions;
    private readonly WatchEvents _events;

    public WatchOSAltimeter(IPermissions permissions, WatchEvents events)
    {
        _permissions = permissions;
        _events = events;
        _sensor = new(WatchOSSensorKind.Altimeter, "altimeter", SensorNumbers.ToAltimeter, OnReading);
    }

    public event EventHandler<AltimeterChangedEventArgs>? ReadingChanged;

    public bool IsSupported => _sensor.IsSupported;

    public bool IsMonitoring => _sensor.IsMonitoring;

    public Task StartAsync()
    {
        return _sensor.StartWithMotionDataAsync(_permissions);
    }

    public void Stop()
    {
        _sensor.Stop();
    }

    public void Dispose()
    {
        _sensor.Dispose();
    }

    private void OnReading(AltimeterData data)
    {
        _events.Raise(ReadingChanged, this, new AltimeterChangedEventArgs(data));
    }
}

internal sealed class WatchOSPedometer : IPedometer, IDisposable
{
    private readonly WatchOSSensor<PedometerData> _sensor;
    private readonly IPermissions _permissions;
    private readonly WatchEvents _events;

    public WatchOSPedometer(IPermissions permissions, WatchEvents events)
    {
        _permissions = permissions;
        _events = events;
        _sensor = new(WatchOSSensorKind.Pedometer, "pedometer", SensorNumbers.ToPedometer, OnReading);
    }

    public event EventHandler<PedometerChangedEventArgs>? ReadingChanged;

    public bool IsSupported => _sensor.IsSupported;

    public IReadOnlyCollection<PedometerMetric> Metrics => IsSupported ? SensorNumbers.ToPedometerMetrics(WatchOSNative.PedometerMetrics()) : [];

    public bool IsMonitoring => _sensor.IsMonitoring;

    public Task StartAsync()
    {
        return _sensor.StartWithMotionDataAsync(_permissions);
    }

    public void Stop()
    {
        _sensor.Stop();
    }

    public void Dispose()
    {
        _sensor.Dispose();
    }

    private void OnReading(PedometerData data)
    {
        _events.Raise(ReadingChanged, this, new PedometerChangedEventArgs(data));
    }
}
