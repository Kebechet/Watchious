using System.Numerics;

namespace Watchious.Essentials;

// The numbers that the watchOS host sends for a reading (platforms/watchOS/Host/Sensors.swift), to the app or in live mode to the computer.
// NaN stands for a value that the watch doesn't know.
internal static class SensorNumbers
{
    public static Vector3 ToVector(double[] values, int first = 0)
    {
        return new Vector3((float)values[first], (float)values[first + 1], (float)values[first + 2]);
    }

    public static DeviceMotionData ToDeviceMotion(double[] values)
    {
        return new DeviceMotionData(ToVector(values), ToVector(values, 3));
    }

    public static AltimeterData ToAltimeter(double[] values)
    {
        return new AltimeterData(values[0]) { Altitude = Known(values[1]), Accuracy = Known(values[2]) };
    }

    // Core Motion counts steps in a second, and tells the pace in seconds for a metre.
    public static PedometerData ToPedometer(double[] values)
    {
        return new PedometerData((long)values[0])
        {
            Distance = Known(values[1]),
            FloorsAscended = (int?)Known(values[2]),
            FloorsDescended = (int?)Known(values[3]),
            Cadence = Known(values[4]) * 60,
            Speed = ToSpeed(values[5]),
            AverageSpeed = ToSpeed(values[6]),
        };
    }

    // The bits of watchious_pedometer_metrics are PedometerMetric's.
    public static IReadOnlyCollection<PedometerMetric> ToPedometerMetrics(int bits)
    {
        return [.. Enum.GetValues<PedometerMetric>().Where(metric => (bits & 1 << (int)metric) != 0)];
    }

    private static double? Known(double value)
    {
        return double.IsNaN(value) ? null : value;
    }

    private static double? ToSpeed(double pace)
    {
        return pace > 0 ? 1 / pace : null;
    }
}
