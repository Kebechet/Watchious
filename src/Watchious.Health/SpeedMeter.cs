namespace Watchious.Health;

// The speed over the last moments, from the distance so far. HealthKit tells the distance of every kind of workout that has one,
// but the speed of only a few, and Health Services leave it out for some.
internal sealed class SpeedMeter(TimeProvider timeProvider)
{
    // Long enough to even out a distance that comes in steps, short enough to follow the user.
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan Shortest = TimeSpan.FromSeconds(5);

    private readonly Queue<Sample> _samples = new();

    // In meters per second, null until there is enough to tell.
    public double? Add(double distanceMeters)
    {
        var now = new Sample(timeProvider.GetTimestamp(), distanceMeters);
        _samples.Enqueue(now);
        // One sample from before the window stays, so that a speed covers all of it.
        while (_samples.Count > 2 && timeProvider.GetElapsedTime(_samples.ElementAt(1).Timestamp, now.Timestamp) >= Window)
        {
            _samples.Dequeue();
        }

        var first = _samples.Peek();
        var elapsed = timeProvider.GetElapsedTime(first.Timestamp, now.Timestamp);
        return elapsed < Shortest ? null : (now.DistanceMeters - first.DistanceMeters) / elapsed.TotalSeconds;
    }

    public void Reset()
    {
        _samples.Clear();
    }

    private readonly record struct Sample(long Timestamp, double DistanceMeters);
}
