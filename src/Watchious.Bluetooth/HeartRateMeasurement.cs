using System.Buffers.Binary;

namespace Watchious.Bluetooth;

/// <summary>What a heart rate strap measured.</summary>
/// <param name="BeatsPerMinute">The heart rate.</param>
/// <param name="HasSkinContact">Whether the strap touches the skin. Null when it can't tell.</param>
/// <param name="BeatIntervals">
/// The times between the last beats, the oldest first, from which an app can compute the heart rate variability. Empty when the strap
/// doesn't tell them.
/// </param>
public sealed record HeartRateMeasurement(int BeatsPerMinute, bool? HasSkinContact, IReadOnlyList<TimeSpan> BeatIntervals)
{
    // The bits of the first byte: https://bitbucket.org/bluetooth-SIG/public/src/main/gss/org.bluetooth.characteristic.heart_rate_measurement.yaml
    private const int IsLongRate = 1;
    private const int IsTouching = 2;
    private const int CanTellContact = 4;
    private const int HasEnergy = 8;
    private const int HasIntervals = 16;

    // The strap tells the time between two beats in 1/1024 of a second.
    private const double IntervalsPerSecond = 1024;

    /// <summary>Reads the value of the characteristic Heart Rate Measurement (2A37).</summary>
    /// <param name="value">The value as the strap sent it.</param>
    /// <returns>The measurement, or null for a value that is too short.</returns>
    public static HeartRateMeasurement? Read(ReadOnlySpan<byte> value)
    {
        if (value.IsEmpty)
        {
            return null;
        }

        var flags = value[0];
        var rateLength = (flags & IsLongRate) != 0 ? 2 : 1;
        var rest = value[1..];
        if (rest.Length < rateLength)
        {
            return null;
        }

        var rate = rateLength == 2 ? BinaryPrimitives.ReadUInt16LittleEndian(rest) : rest[0];
        rest = rest[rateLength..];
        if ((flags & HasEnergy) != 0)
        {
            rest = rest.Length < 2 ? [] : rest[2..];
        }

        List<TimeSpan> intervals = [];
        while ((flags & HasIntervals) != 0 && rest.Length >= 2)
        {
            intervals.Add(TimeSpan.FromSeconds(BinaryPrimitives.ReadUInt16LittleEndian(rest) / IntervalsPerSecond));
            rest = rest[2..];
        }

        return new HeartRateMeasurement(rate, (flags & CanTellContact) != 0 ? (flags & IsTouching) != 0 : null, intervals);
    }
}
