namespace Watchious.Preview;

// Calls back again and again on a background thread, as a watch's sensors do, and not again before the last call is done.
internal sealed class PreviewTicker : IDisposable
{
    private readonly Action _tick;
    private readonly ITimer _timer;
    private int _isTicking;
    private volatile bool _isStopped;

    public PreviewTicker(TimeProvider clock, TimeSpan interval, Action tick)
    {
        _tick = tick;
        _timer = clock.CreateTimer(_ => Tick(), null, interval, interval);
    }

    public void Dispose()
    {
        _isStopped = true;
        _timer.Dispose();
    }

    private void Tick()
    {
        if (_isStopped || Interlocked.Exchange(ref _isTicking, 1) == 1)
        {
            return;
        }

        try
        {
            _tick();
        }
        finally
        {
            Volatile.Write(ref _isTicking, 0);
        }
    }
}
