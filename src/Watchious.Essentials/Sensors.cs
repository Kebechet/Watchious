using System.Numerics;

namespace Watchious.Essentials;

/// <summary>How often a sensor reports. MAUI Essentials' sensors have it too.</summary>
/// <remarks>
/// Start throws FeatureNotSupportedException when IsSupported is false, and InvalidOperationException while the sensor is
/// already monitoring. ReadingChanged is raised on the platform's thread, often many times a second; a page updates itself
/// through InvokeAsync.
/// </remarks>
public enum SensorSpeed
{
    /// <summary>About 5 readings a second.</summary>
    Default,

    /// <summary>About 16 a second, for the UI.</summary>
    UI,

    /// <summary>About 50 a second.</summary>
    Game,

    /// <summary>
    /// As fast as the watch delivers them. On Wear OS the accelerometer, gyroscope and magnetometer give at most 200 a second
    /// to an app without the permission HIGH_SAMPLING_RATE_SENSORS.
    /// </summary>
    Fastest,
}

/// <summary>MAUI Essentials' IAccelerometer: how the watch is accelerated, gravity included.</summary>
/// <remarks>
/// In g, with the axes as on Android: x to the right of the screen, y up, z out of it. A watch lying flat reads (0, 0, 1).
/// </remarks>
public interface IAccelerometer
{
    /// <summary>Whether the watch has the sensor.</summary>
    bool IsSupported { get; }

    /// <summary>Whether the sensor is on.</summary>
    bool IsMonitoring { get; }

    /// <summary>Turns the sensor on.</summary>
    /// <param name="sensorSpeed">How often it reports.</param>
    /// <exception cref="FeatureNotSupportedException">IsSupported is false.</exception>
    /// <exception cref="InvalidOperationException">The sensor is already on.</exception>
    void Start(SensorSpeed sensorSpeed);

    /// <summary>Turns the sensor off.</summary>
    void Stop();

    /// <summary>A new reading, on the platform's thread; a page updates itself through InvokeAsync.</summary>
    event EventHandler<AccelerometerChangedEventArgs>? ReadingChanged;
}

/// <summary>What the sensor measured: the acceleration.</summary>
/// <param name="Acceleration">In g, along each axis.</param>
public readonly record struct AccelerometerData(Vector3 Acceleration);

/// <summary>What IAccelerometer.ReadingChanged tells.</summary>
/// <param name="reading">What the sensor measured.</param>
public sealed class AccelerometerChangedEventArgs(AccelerometerData reading) : EventArgs
{
    /// <summary>What the sensor measured.</summary>
    public AccelerometerData Reading { get; } = reading;
}

/// <summary>MAUI Essentials' IGyroscope: how fast the watch turns, in radians per second around each axis.</summary>
public interface IGyroscope
{
    /// <summary>Whether the watch has the sensor.</summary>
    bool IsSupported { get; }

    /// <summary>Whether the sensor is on.</summary>
    bool IsMonitoring { get; }

    /// <summary>Turns the sensor on.</summary>
    /// <param name="sensorSpeed">How often it reports.</param>
    /// <exception cref="FeatureNotSupportedException">IsSupported is false.</exception>
    /// <exception cref="InvalidOperationException">The sensor is already on.</exception>
    void Start(SensorSpeed sensorSpeed);

    /// <summary>Turns the sensor off.</summary>
    void Stop();

    /// <summary>A new reading, on the platform's thread; a page updates itself through InvokeAsync.</summary>
    event EventHandler<GyroscopeChangedEventArgs>? ReadingChanged;
}

/// <summary>What the sensor measured: how fast the watch turns.</summary>
/// <param name="AngularVelocity">In radians per second, around each axis.</param>
public readonly record struct GyroscopeData(Vector3 AngularVelocity);

/// <summary>What IGyroscope.ReadingChanged tells.</summary>
/// <param name="reading">What the sensor measured.</param>
public sealed class GyroscopeChangedEventArgs(GyroscopeData reading) : EventArgs
{
    /// <summary>What the sensor measured.</summary>
    public GyroscopeData Reading { get; } = reading;
}

/// <summary>
/// MAUI Essentials' IMagnetometer: the magnetic field around the watch, in microteslas. Apple Watch apps have no raw
/// magnetometer, so it isn't supported on watchOS.
/// </summary>
public interface IMagnetometer
{
    /// <summary>Whether the watch has the sensor.</summary>
    bool IsSupported { get; }

    /// <summary>Whether the sensor is on.</summary>
    bool IsMonitoring { get; }

    /// <summary>Turns the sensor on.</summary>
    /// <param name="sensorSpeed">How often it reports.</param>
    /// <exception cref="FeatureNotSupportedException">IsSupported is false.</exception>
    /// <exception cref="InvalidOperationException">The sensor is already on.</exception>
    void Start(SensorSpeed sensorSpeed);

    /// <summary>Turns the sensor off.</summary>
    void Stop();

    /// <summary>A new reading, on the platform's thread; a page updates itself through InvokeAsync.</summary>
    event EventHandler<MagnetometerChangedEventArgs>? ReadingChanged;
}

/// <summary>What the sensor measured: the magnetic field.</summary>
/// <param name="MagneticField">In microteslas, along each axis.</param>
public readonly record struct MagnetometerData(Vector3 MagneticField);

/// <summary>What IMagnetometer.ReadingChanged tells.</summary>
/// <param name="reading">What the sensor measured.</param>
public sealed class MagnetometerChangedEventArgs(MagnetometerData reading) : EventArgs
{
    /// <summary>What the sensor measured.</summary>
    public MagnetometerData Reading { get; } = reading;
}

/// <summary>
/// MAUI Essentials' ICompass: where the watch points, in degrees from magnetic north, clockwise. On watchOS the app needs the
/// usage description Location, as for IGeolocation.
/// </summary>
public interface ICompass
{
    /// <summary>Whether the watch has the sensor.</summary>
    bool IsSupported { get; }

    /// <summary>Whether the sensor is on.</summary>
    bool IsMonitoring { get; }

    /// <summary>Turns the sensor on.</summary>
    /// <param name="sensorSpeed">How often it reports.</param>
    /// <exception cref="FeatureNotSupportedException">IsSupported is false.</exception>
    /// <exception cref="InvalidOperationException">The sensor is already on.</exception>
    void Start(SensorSpeed sensorSpeed);

    /// <summary>Turns the sensor off.</summary>
    void Stop();

    /// <summary>A new reading, on the platform's thread; a page updates itself through InvokeAsync.</summary>
    event EventHandler<CompassChangedEventArgs>? ReadingChanged;
}

/// <summary>What the sensor measured: where the watch points.</summary>
/// <param name="HeadingMagneticNorth">In degrees from magnetic north, clockwise.</param>
public readonly record struct CompassData(double HeadingMagneticNorth);

/// <summary>What ICompass.ReadingChanged tells.</summary>
/// <param name="reading">What the sensor measured.</param>
public sealed class CompassChangedEventArgs(CompassData reading) : EventArgs
{
    /// <summary>What the sensor measured.</summary>
    public CompassData Reading { get; } = reading;
}

/// <summary>
/// MAUI Essentials' IBarometer: the air pressure in hectopascals. watchOS asks for the Motion &amp; Fitness permission, for
/// which the app needs the usage description Motion, as for IPedometer.
/// </summary>
public interface IBarometer
{
    /// <summary>Whether the watch has the sensor.</summary>
    bool IsSupported { get; }

    /// <summary>Whether the sensor is on.</summary>
    bool IsMonitoring { get; }

    /// <summary>Turns the sensor on.</summary>
    /// <param name="sensorSpeed">How often it reports.</param>
    /// <exception cref="FeatureNotSupportedException">IsSupported is false.</exception>
    /// <exception cref="InvalidOperationException">The sensor is already on.</exception>
    void Start(SensorSpeed sensorSpeed);

    /// <summary>Turns the sensor off.</summary>
    void Stop();

    /// <summary>A new reading, on the platform's thread; a page updates itself through InvokeAsync.</summary>
    event EventHandler<BarometerChangedEventArgs>? ReadingChanged;
}

/// <summary>What the sensor measured: the air pressure.</summary>
/// <param name="PressureInHectopascals">In hectopascals.</param>
public readonly record struct BarometerData(double PressureInHectopascals);

/// <summary>What IBarometer.ReadingChanged tells.</summary>
/// <param name="reading">What the sensor measured.</param>
public sealed class BarometerChangedEventArgs(BarometerData reading) : EventArgs
{
    /// <summary>What the sensor measured.</summary>
    public BarometerData Reading { get; } = reading;
}

/// <summary>
/// What an accelerometer feels, taken apart: gravity, and what the wrist does (MAUI has only the sum of both, IAccelerometer).
/// CMDeviceMotion on watchOS, the gravity and linear acceleration sensors on Wear OS.
/// </summary>
public interface IDeviceMotion
{
    /// <summary>Whether the watch has the sensors for it.</summary>
    bool IsSupported { get; }

    /// <summary>Whether the sensors are on.</summary>
    bool IsMonitoring { get; }

    /// <summary>Turns the sensors on.</summary>
    /// <param name="sensorSpeed">How often they report.</param>
    /// <exception cref="FeatureNotSupportedException">IsSupported is false.</exception>
    /// <exception cref="InvalidOperationException">The sensors are already on.</exception>
    void Start(SensorSpeed sensorSpeed);

    /// <summary>Turns the sensors off.</summary>
    void Stop();

    /// <summary>A new reading, on the platform's thread; a page updates itself through InvokeAsync.</summary>
    event EventHandler<DeviceMotionChangedEventArgs>? ReadingChanged;
}

/// <summary>What the sensors measured, in g, with the axes of IAccelerometer.</summary>
/// <param name="Gravity">Where up is: (0, 0, 1) for a watch lying flat.</param>
/// <param name="UserAcceleration">How the user moves the watch: 0 in all directions for one that lies still.</param>
public readonly record struct DeviceMotionData(Vector3 Gravity, Vector3 UserAcceleration);

/// <summary>What IDeviceMotion.ReadingChanged tells.</summary>
/// <param name="reading">What the sensors measured.</param>
public sealed class DeviceMotionChangedEventArgs(DeviceMotionData reading) : EventArgs
{
    /// <summary>What the sensors measured.</summary>
    public DeviceMotionData Reading { get; } = reading;
}

/// <summary>MAUI Essentials' IOrientationSensor: the watch's rotation in space as a quaternion.</summary>
public interface IOrientationSensor
{
    /// <summary>Whether the watch has the sensor.</summary>
    bool IsSupported { get; }

    /// <summary>Whether the sensor is on.</summary>
    bool IsMonitoring { get; }

    /// <summary>Turns the sensor on.</summary>
    /// <param name="sensorSpeed">How often it reports.</param>
    /// <exception cref="FeatureNotSupportedException">IsSupported is false.</exception>
    /// <exception cref="InvalidOperationException">The sensor is already on.</exception>
    void Start(SensorSpeed sensorSpeed);

    /// <summary>Turns the sensor off.</summary>
    void Stop();

    /// <summary>A new reading, on the platform's thread; a page updates itself through InvokeAsync.</summary>
    event EventHandler<OrientationSensorChangedEventArgs>? ReadingChanged;
}

/// <summary>What the sensor measured: the watch's rotation in space.</summary>
/// <param name="Orientation">As a quaternion.</param>
public readonly record struct OrientationSensorData(Quaternion Orientation);

/// <summary>What IOrientationSensor.ReadingChanged tells.</summary>
/// <param name="reading">What the sensor measured.</param>
public sealed class OrientationSensorChangedEventArgs(OrientationSensorData reading) : EventArgs
{
    /// <summary>What the sensor measured.</summary>
    public OrientationSensorData Reading { get; } = reading;
}
