namespace Watchious.Hosts.WearOS.Essentials;

// Android's LocationManager doesn't say that the positions have stopped: a watch without a GPS of its own lost its phone, or one
// with it went indoors. This says it once, when none has come for a while, and again only after the next one has.
internal sealed class PositionTimeout : IDisposable
{
    // The first position under the open sky, and each one at a low accuracy, may take most of it.
    private static readonly TimeSpan Shortest = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Late = TimeSpan.FromSeconds(5);

    private readonly TimeSpan _time;
    private readonly TimeProvider _clock;
    private readonly Action _passed;
    private readonly ITimer _timer;
    private DateTimeOffset _restartedAt;

    public PositionTimeout(TimeSpan minimumTime, TimeSpan maximumDelay, TimeProvider clock, Action passed)
    {
        _time = TimeSpan.FromTicks(Math.Max(Shortest.Ticks, 3 * minimumTime.Ticks)) + maximumDelay;
        _clock = clock;
        _passed = passed;
        _restartedAt = clock.GetUtcNow();
        _timer = clock.CreateTimer(_ => OnTimer(), null, _time, Timeout.InfiniteTimeSpan);
    }

    public void Restart()
    {
        _restartedAt = _clock.GetUtcNow();
        _timer.Change(_time, Timeout.InfiniteTimeSpan);
    }

    public void Stop()
    {
        _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public void Dispose()
    {
        _timer.Dispose();
    }

    // Android freezes an app that isn't on the screen, and the timer then comes late, before any position could.
    private void OnTimer()
    {
        if (_clock.GetUtcNow() - _restartedAt > _time + Late)
        {
            Restart();
            return;
        }

        _passed();
    }
}
