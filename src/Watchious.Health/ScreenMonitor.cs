using Watchious.Essentials;

namespace Watchious.Health;

// Something that the watch measures for a page: on from StartAsync until StopAsync, but not while the app is off the screen. name says
// whose fault an error is in the log.
internal sealed class ScreenMonitor : IDisposable
{
    private readonly IAppLifecycle _lifecycle;
    private readonly WatchEvents _events;
    private readonly string _name;
    private readonly Func<Task> _stop;
    // One change at a time: the app's calls, and the app leaving the screen or coming back.
    private readonly SemaphoreSlim _changes = new(1, 1);
    private Func<Task> _start = () => Task.CompletedTask;
    private volatile bool _isOn;
    private bool _isMeasuring;

    public ScreenMonitor(IAppLifecycle lifecycle, WatchEvents events, string name, Func<Task> stop)
    {
        _lifecycle = lifecycle;
        _events = events;
        _name = name;
        _stop = stop;
        _lifecycle.StateChanged += OnAppStateChanged;
    }

    public bool IsOn => _isOn;

    public Task StartAsync(Func<Task> start)
    {
        return ChangeAsync(async () =>
        {
            if (_isOn)
            {
                throw new InvalidOperationException($"{_name} is already monitored; call Stop first.");
            }

            _start = start;
            await MeasureAsync();
        });
    }

    public Task StopAsync()
    {
        return ChangeAsync(async () =>
        {
            _isOn = false;
            await StopMeasuringAsync();
        });
    }

    // For a measurement that the watch can't do beside this one.
    public Task InterruptAsync(Func<Task> measure)
    {
        return ChangeAsync(async () =>
        {
            var wasMeasuring = _isMeasuring;
            await StopMeasuringAsync();
            try
            {
                await measure();
            }
            finally
            {
                if (wasMeasuring)
                {
                    await MeasureAsync();
                }
            }
        });
    }

    public void Dispose()
    {
        _lifecycle.StateChanged -= OnAppStateChanged;
        _ = _events.RunAsync(StopAsync, _name);
    }

    private async Task ChangeAsync(Func<Task> change)
    {
        await _changes.WaitAsync();
        try
        {
            await change();
        }
        finally
        {
            _changes.Release();
        }
    }

    // Called with _changes, as is StopMeasuringAsync.
    private async Task MeasureAsync()
    {
        var wasOn = _isOn;
        // Before the first value, which can come before the start completes.
        _isOn = true;
        try
        {
            await _start();
            _isMeasuring = true;
        }
        catch
        {
            _isOn = wasOn;
            throw;
        }
    }

    private async Task StopMeasuringAsync()
    {
        if (_isMeasuring)
        {
            _isMeasuring = false;
            await _stop();
        }
    }

    private void OnAppStateChanged(object? sender, AppStateChangedEventArgs args)
    {
        if (_isOn)
        {
            _ = _events.RunAsync(() => ChangeAsync(FollowScreenAsync), _name);
        }
    }

    // Google asks an app to measure only while the user looks at it:
    // https://developer.android.com/health-and-fitness/health-services/health-services-measure-client
    private async Task FollowScreenAsync()
    {
        var isOnScreen = _lifecycle.State != AppState.Background;
        if (!isOnScreen)
        {
            await StopMeasuringAsync();
        }
        else if (_isOn && !_isMeasuring)
        {
            await MeasureAsync();
        }
    }
}
