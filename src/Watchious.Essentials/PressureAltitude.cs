namespace Watchious.Essentials;

// The height from the air pressure on Wear OS, whose sensor reports it several times a second, each time a little off: the average of a
// second is one height, and the first one is 0.
internal sealed class PressureAltitude(TimeProvider clock)
{
    private const double SeaLevelPressure = 1013.25;

    private long? _start;
    private double _sum;
    private int _count;
    private double? _firstAltitude;

    // How much higher the watch is than at the first second, once in each second.
    public double? Add(double hectopascals)
    {
        _start ??= clock.GetTimestamp();
        _sum += hectopascals;
        _count++;
        if (clock.GetElapsedTime(_start.Value) < TimeSpan.FromSeconds(1))
        {
            return null;
        }

        var altitude = FindAltitude(_sum / _count);
        _start = null;
        _sum = 0;
        _count = 0;
        _firstAltitude ??= altitude;
        return altitude - _firstAltitude;
    }

    // As Android's SensorManager.getAltitude, for the pressure at sea level that a standard day has. On other days the height is wrong, but
    // the difference of two isn't by much: https://developer.android.com/reference/android/hardware/SensorManager#getAltitude(float,%20float)
    private static double FindAltitude(double hectopascals)
    {
        return 44330 * (1 - Math.Pow(hectopascals / SeaLevelPressure, 1 / 5.255));
    }
}
