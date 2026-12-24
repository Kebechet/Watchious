namespace Watchious.Core.Tests;

internal sealed class ManualClock : TimeProvider
{
    private readonly List<ManualTimer> _timers = [];
    private DateTimeOffset _now = new(2026, 11, 24, 18, 0, 0, TimeSpan.Zero);

    public ManualClock()
    {
        Start = _now;
    }

    public DateTimeOffset Start { get; }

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
            timer.Due = _now + timer.Period;
            timer.Callback();
        }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(_timers) { Callback = () => callback(state), Due = _now + dueTime, Period = period };
        _timers.Add(timer);
        return timer;
    }

    private sealed class ManualTimer(List<ManualTimer> timers) : ITimer
    {
        public required Action Callback { get; init; }

        public DateTimeOffset Due { get; set; }

        public TimeSpan Period { get; init; }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            throw new NotSupportedException();
        }

        public void Dispose()
        {
            timers.Remove(this);
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
