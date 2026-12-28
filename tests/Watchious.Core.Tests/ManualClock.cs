namespace Watchious.Core.Tests;

internal sealed class ManualClock : TimeProvider
{
    private readonly List<ManualTimer> _timers = [];
    private DateTimeOffset _now;

    public ManualClock()
        : this(new DateTimeOffset(2026, 11, 24, 18, 0, 0, TimeSpan.Zero))
    {
    }

    public ManualClock(DateTimeOffset start)
    {
        Start = start;
        _now = start;
    }

    public DateTimeOffset Start { get; }

    // How long until a timer wakes the app, or null when none does.
    public TimeSpan? NextTimer
    {
        get
        {
            var due = _timers.Select(timer => timer.Due).DefaultIfEmpty(DateTimeOffset.MaxValue).Min();
            return due == DateTimeOffset.MaxValue ? null : due - _now;
        }
    }

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp()
    {
        return _now.Ticks;
    }

    public override DateTimeOffset GetUtcNow()
    {
        return _now;
    }

    public void Advance(TimeSpan time)
    {
        _now += time;
        foreach (var timer in _timers.Where(timer => _now >= timer.Due).ToList())
        {
            timer.Due = After(timer.Period);
            timer.Callback();
        }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(this) { Callback = () => callback(state), Due = After(dueTime), Period = period };
        _timers.Add(timer);
        return timer;
    }

    private DateTimeOffset After(TimeSpan time)
    {
        return time == Timeout.InfiniteTimeSpan ? DateTimeOffset.MaxValue : _now + time;
    }

    private sealed class ManualTimer(ManualClock clock) : ITimer
    {
        public required Action Callback { get; init; }

        public DateTimeOffset Due { get; set; }

        public TimeSpan Period { get; set; }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            Due = clock.After(dueTime);
            Period = period;
            return true;
        }

        public void Dispose()
        {
            clock._timers.Remove(this);
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
