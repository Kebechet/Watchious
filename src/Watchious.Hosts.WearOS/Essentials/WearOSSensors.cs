using System.Numerics;
using Android.Content;
using Android.Content.PM;
using Android.Hardware;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

// One Android sensor, listened to while monitoring; each SensorEvent's values become a reading.
internal sealed class WearOSSensor<TData>(Context context, SensorType type, string name, Func<IList<float>, TData> read, Action<TData> received)
    : Java.Lang.Object, ISensorEventListener
{
    // 200 readings a second: all that Android 12 and newer give an app without HIGH_SAMPLING_RATE_SENSORS. A debuggable one
    // gets a SecurityException when it asks for more: https://developer.android.com/develop/sensors-and-location/sensors/sensors_overview
    private const int FastestWithoutPermissionMicroseconds = 5000;

    private readonly SensorManager _manager = (SensorManager)context.GetSystemService(Context.SensorService)!;
    private readonly Lock _lock = new();

    public bool IsSupported => _manager.GetDefaultSensor(type) is not null;

    public bool IsMonitoring { get; private set; }

    public void Start(SensorSpeed sensorSpeed)
    {
        lock (_lock)
        {
            var sensor = _manager.GetDefaultSensor(type)
                ?? throw new FeatureNotSupportedException($"This watch has no {name}.");
            if (IsMonitoring)
            {
                throw new InvalidOperationException($"The {name} is already monitoring; call Stop first.");
            }

            var delay = sensorSpeed switch
            {
                SensorSpeed.UI => SensorDelay.Ui,
                SensorSpeed.Game => SensorDelay.Game,
                SensorSpeed.Fastest => IsLimited() ? (SensorDelay)FastestWithoutPermissionMicroseconds : SensorDelay.Fastest,
                _ => SensorDelay.Normal,
            };
            _manager.RegisterListener(this, sensor, delay);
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

            _manager.UnregisterListener(this);
            IsMonitoring = false;
        }
    }

    public void OnSensorChanged(SensorEvent? e)
    {
        var values = e?.Values;
        if (values is not null && IsMonitoring)
        {
            received(read(values));
        }
    }

    public void OnAccuracyChanged(Sensor? sensor, SensorStatus accuracy)
    {
    }

    private bool IsLimited()
    {
        return OperatingSystem.IsAndroidVersionAtLeast(31)
            && type is SensorType.Accelerometer or SensorType.Gyroscope or SensorType.MagneticField
            && context.CheckSelfPermission(Android.Manifest.Permission.HighSamplingRateSensors) != Permission.Granted;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Stop();
        }

        base.Dispose(disposing);
    }
}

internal sealed class WearOSAccelerometer : IAccelerometer, IDisposable
{
    private readonly WearOSSensor<AccelerometerData> _sensor;
    private readonly WatchEvents _events;

    public WearOSAccelerometer(Context context, WatchEvents events)
    {
        _events = events;
        _sensor = new(context, SensorType.Accelerometer, "accelerometer", Read, OnReading);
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

    // Android reports m/s²; MAUI Essentials, and this, report g.
    private static AccelerometerData Read(IList<float> values)
    {
        return new AccelerometerData(new Vector3(values[0], values[1], values[2]) / SensorManager.GravityEarth);
    }

    private void OnReading(AccelerometerData data)
    {
        _events.Raise(ReadingChanged, this, new AccelerometerChangedEventArgs(data));
    }
}

internal sealed class WearOSGyroscope : IGyroscope, IDisposable
{
    private readonly WearOSSensor<GyroscopeData> _sensor;
    private readonly WatchEvents _events;

    public WearOSGyroscope(Context context, WatchEvents events)
    {
        _events = events;
        _sensor = new(context, SensorType.Gyroscope, "gyroscope", Read, OnReading);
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

    private static GyroscopeData Read(IList<float> values)
    {
        return new GyroscopeData(new Vector3(values[0], values[1], values[2]));
    }

    private void OnReading(GyroscopeData data)
    {
        _events.Raise(ReadingChanged, this, new GyroscopeChangedEventArgs(data));
    }
}

internal sealed class WearOSMagnetometer : IMagnetometer, IDisposable
{
    private readonly WearOSSensor<MagnetometerData> _sensor;
    private readonly WatchEvents _events;

    public WearOSMagnetometer(Context context, WatchEvents events)
    {
        _events = events;
        _sensor = new(context, SensorType.MagneticField, "magnetometer", Read, OnReading);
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

    private static MagnetometerData Read(IList<float> values)
    {
        return new MagnetometerData(new Vector3(values[0], values[1], values[2]));
    }

    private void OnReading(MagnetometerData data)
    {
        _events.Raise(ReadingChanged, this, new MagnetometerChangedEventArgs(data));
    }
}

// Android has no compass sensor: the heading is the azimuth of the rotation vector, which fuses the magnetometer with
// the accelerometer and gyroscope.
internal sealed class WearOSCompass : ICompass, IDisposable
{
    private readonly WearOSSensor<CompassData> _sensor;
    private readonly WatchEvents _events;

    public WearOSCompass(Context context, WatchEvents events)
    {
        _events = events;
        _sensor = new(context, SensorType.RotationVector, "compass", Read, OnReading);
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

    private static CompassData Read(IList<float> values)
    {
        var rotation = new float[9];
        SensorManager.GetRotationMatrixFromVector(rotation, [.. values]);
        var orientation = new float[3];
        SensorManager.GetOrientation(rotation, orientation);
        var degrees = orientation[0] * 180.0 / Math.PI;
        return new CompassData((degrees + 360) % 360);
    }

    private void OnReading(CompassData data)
    {
        _events.Raise(ReadingChanged, this, new CompassChangedEventArgs(data));
    }
}

internal sealed class WearOSBarometer : IBarometer, IDisposable
{
    private readonly WearOSSensor<BarometerData> _sensor;
    private readonly WatchEvents _events;

    public WearOSBarometer(Context context, WatchEvents events)
    {
        _events = events;
        _sensor = new(context, SensorType.Pressure, "barometer", Read, OnReading);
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

    private static BarometerData Read(IList<float> values)
    {
        return new BarometerData(values[0]);
    }

    private void OnReading(BarometerData data)
    {
        _events.Raise(ReadingChanged, this, new BarometerChangedEventArgs(data));
    }
}

// From the air pressure, which needs no permission.
internal sealed class WearOSAltimeter : IAltimeter, IDisposable
{
    private readonly WearOSSensor<double> _sensor;
    private readonly WatchEvents _events;
    private readonly TimeProvider _clock;
    private PressureAltitude _altitude;

    public WearOSAltimeter(Context context, WatchEvents events, TimeProvider clock)
    {
        _events = events;
        _clock = clock;
        _altitude = new PressureAltitude(clock);
        _sensor = new(context, SensorType.Pressure, "pressure sensor for an altimeter", Read, OnPressure);
    }

    public event EventHandler<AltimeterChangedEventArgs>? ReadingChanged;

    public bool IsSupported => _sensor.IsSupported;

    public bool IsMonitoring => _sensor.IsMonitoring;

    public Task StartAsync()
    {
        if (!IsMonitoring)
        {
            _altitude = new PressureAltitude(_clock);
        }

        _sensor.Start(SensorSpeed.Default);
        return Task.CompletedTask;
    }

    public void Stop()
    {
        _sensor.Stop();
    }

    public void Dispose()
    {
        _sensor.Dispose();
    }

    private static double Read(IList<float> values)
    {
        return values[0];
    }

    private void OnPressure(double pressure)
    {
        var altitude = _altitude.Add(pressure);
        if (altitude is not null)
        {
            _events.Raise(ReadingChanged, this, new AltimeterChangedEventArgs(new AltimeterData(altitude.Value)));
        }
    }
}

// Android has a sensor for each half; a reading of the user's movement takes the latest gravity along.
internal sealed class WearOSDeviceMotion : IDeviceMotion, IDisposable
{
    private const string Name = "sensor for gravity and the user's movement";

    private readonly WearOSSensor<Vector3> _gravitySensor;
    private readonly WearOSSensor<Vector3> _movementSensor;
    private readonly WatchEvents _events;
    private Vector3? _gravity;

    public WearOSDeviceMotion(Context context, WatchEvents events)
    {
        _events = events;
        _gravitySensor = new(context, SensorType.Gravity, Name, Read, OnGravity);
        _movementSensor = new(context, SensorType.LinearAcceleration, Name, Read, OnMovement);
    }

    public event EventHandler<DeviceMotionChangedEventArgs>? ReadingChanged;

    public bool IsSupported => _gravitySensor.IsSupported && _movementSensor.IsSupported;

    public bool IsMonitoring => _movementSensor.IsMonitoring;

    public void Start(SensorSpeed sensorSpeed)
    {
        if (!IsSupported)
        {
            throw new FeatureNotSupportedException($"This watch has no {Name}.");
        }

        _movementSensor.Start(sensorSpeed);
        _gravitySensor.Start(sensorSpeed);
    }

    public void Stop()
    {
        _movementSensor.Stop();
        _gravitySensor.Stop();
        _gravity = null;
    }

    public void Dispose()
    {
        _movementSensor.Dispose();
        _gravitySensor.Dispose();
    }

    // Android reports m/s².
    private static Vector3 Read(IList<float> values)
    {
        return new Vector3(values[0], values[1], values[2]) / SensorManager.GravityEarth;
    }

    private void OnGravity(Vector3 gravity)
    {
        _gravity = gravity;
    }

    private void OnMovement(Vector3 movement)
    {
        if (_gravity is not null)
        {
            _events.Raise(ReadingChanged, this, new DeviceMotionChangedEventArgs(new DeviceMotionData(_gravity.Value, movement)));
        }
    }
}

internal sealed class WearOSOrientationSensor : IOrientationSensor, IDisposable
{
    private readonly WearOSSensor<OrientationSensorData> _sensor;
    private readonly WatchEvents _events;

    public WearOSOrientationSensor(Context context, WatchEvents events)
    {
        _events = events;
        _sensor = new(context, SensorType.RotationVector, "orientation sensor", Read, OnReading);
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

    // getQuaternionFromVector returns w, x, y, z.
    private static OrientationSensorData Read(IList<float> values)
    {
        var quaternion = new float[4];
        SensorManager.GetQuaternionFromVector(quaternion, [.. values]);
        return new OrientationSensorData(new Quaternion(quaternion[1], quaternion[2], quaternion[3], quaternion[0]));
    }

    private void OnReading(OrientationSensorData data)
    {
        _events.Raise(ReadingChanged, this, new OrientationSensorChangedEventArgs(data));
    }
}

// The step counter counts from the watch's start; the steps since StartAsync are the difference to its first reading.
internal sealed class WearOSPedometer : IPedometer, IDisposable
{
    private readonly WearOSSensor<long> _sensor;
    private readonly WatchEvents _events;
    private readonly IPermissions _permissions;
    private long? _firstCount;

    public WearOSPedometer(Context context, WatchEvents events, IPermissions permissions)
    {
        _events = events;
        _permissions = permissions;
        _sensor = new(context, SensorType.StepCounter, "step counter", Read, OnCount);
    }

    public event EventHandler<PedometerChangedEventArgs>? ReadingChanged;

    public bool IsSupported => _sensor.IsSupported;

    public IReadOnlyCollection<PedometerMetric> Metrics => IsSupported ? [PedometerMetric.Steps] : [];

    public bool IsMonitoring => _sensor.IsMonitoring;

    public async Task StartAsync()
    {
        if (!IsSupported)
        {
            throw new FeatureNotSupportedException("This watch has no step counter.");
        }

        // Before the baseline is cleared, which would restart a running count.
        if (IsMonitoring)
        {
            throw new InvalidOperationException("The pedometer is already monitoring; call Stop first.");
        }

        await _permissions.EnsureAllowedAsync<Permissions.Motion>("The user didn't allow physical activity.");
        _firstCount = null;
        _sensor.Start(SensorSpeed.Default);
    }

    public void Stop()
    {
        _sensor.Stop();
    }

    public void Dispose()
    {
        _sensor.Dispose();
    }

    private static long Read(IList<float> values)
    {
        return (long)values[0];
    }

    private void OnCount(long count)
    {
        _firstCount ??= count;
        _events.Raise(ReadingChanged, this, new PedometerChangedEventArgs(new PedometerData(count - _firstCount.Value)));
    }
}
