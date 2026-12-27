using Watchious.Essentials;

namespace Watchious.Health;

// What each platform implements under DailyTotalsService.
internal interface IDailyTotalsBackend
{
    Task<IReadOnlyCollection<DailyTotal>> GetSupportedAsync();

    Task<bool> RequestPermissionAsync(IReadOnlyCollection<DailyTotal> totals, CancellationToken cancellationToken);

    // Throws PermissionException. The readings come on any thread, one for each total, first soon after the start.
    // One at a time: the watch replaces the last one with the next.
    Task StartAsync(IReadOnlyCollection<DailyTotal> totals, Action<DailyTotalsReading> received);

    Task StopAsync();
}

// NaN is the answer that the watch has no value.
internal readonly record struct DailyTotalsReading(DateOnly Day, DailyTotal Total, double Value);

internal sealed class DailyTotalsService : IDailyTotalsService, IDisposable
{
    private readonly IHealthBackend _backend;
    private readonly WatchEvents _events;
    private readonly TimeProvider _timeProvider;
    private readonly ScreenMonitor _monitor;
    private readonly Lock _lock = new();
    private DailyTotals? _latest;

    public DailyTotalsService(IHealthBackend backend, IAppLifecycle lifecycle, WatchEvents events, TimeProvider? timeProvider = null)
    {
        _backend = backend;
        _events = events;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _monitor = new ScreenMonitor(lifecycle, events, nameof(IHealthService.Today), backend.Today.StopAsync);
    }

    // How long Get waits for the watch.
    public TimeSpan AnswerTime { get; set; } = TimeSpan.FromSeconds(5);

    public event EventHandler<DailyTotals>? TotalsReceived;

    public bool IsMonitoring => _monitor.IsOn;

    public Task<IReadOnlyCollection<DailyTotal>> GetSupported()
    {
        return _backend.IsSupported ? _backend.Today.GetSupportedAsync() : Task.FromResult<IReadOnlyCollection<DailyTotal>>([]);
    }

    public Task<bool> RequestPermission(IReadOnlyCollection<DailyTotal> totals, CancellationToken cancellationToken = default)
    {
        return _backend.IsSupported ? _backend.Today.RequestPermissionAsync(totals, cancellationToken) : Task.FromResult(false);
    }

    public async Task<DailyTotals> Get(IReadOnlyCollection<DailyTotal> totals)
    {
        var counted = await GetCountedAsync(totals);
        var missing = counted.ToHashSet();
        var isComplete = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        DailyTotals? result = null;
        await _monitor.InterruptAsync(async () =>
        {
            await _backend.Today.StartAsync(counted, reading =>
            {
                lock (_lock)
                {
                    result = Add(result, reading);
                    missing.Remove(reading.Total);
                    if (missing.Count == 0)
                    {
                        isComplete.TrySetResult();
                    }
                }
            });
            try
            {
                await isComplete.Task.WaitAsync(AnswerTime, _timeProvider);
            }
            catch (TimeoutException)
            {
                // What the watch told until now is the answer.
            }
            finally
            {
                await _backend.Today.StopAsync();
            }
        });
        lock (_lock)
        {
            return result ?? new DailyTotals { Day = DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime) };
        }
    }

    public async Task Start(IReadOnlyCollection<DailyTotal> totals)
    {
        var counted = await GetCountedAsync(totals);
        await _monitor.StartAsync(() =>
        {
            lock (_lock)
            {
                _latest = null;
            }

            return _backend.Today.StartAsync(counted, OnReceived);
        });
    }

    public Task Stop()
    {
        return _monitor.StopAsync();
    }

    public void Dispose()
    {
        _monitor.Dispose();
    }

    // Health Services refuses a request that has a total which the watch doesn't count.
    private async Task<IReadOnlyCollection<DailyTotal>> GetCountedAsync(IReadOnlyCollection<DailyTotal> totals)
    {
        ArgumentOutOfRangeException.ThrowIfZero(totals.Count, nameof(totals));
        var supported = await GetSupported();
        IReadOnlyCollection<DailyTotal> counted = [.. totals.Intersect(supported)];
        return counted.Count > 0
            ? counted
            : throw new FeatureNotSupportedException($"{_backend.PlatformName} doesn't count {string.Join(", ", totals)} here.");
    }

    private void OnReceived(DailyTotalsReading reading)
    {
        DailyTotals latest;
        lock (_lock)
        {
            if (!_monitor.IsOn)
            {
                return;
            }

            latest = Add(_latest, reading);
            if (latest == _latest)
            {
                return;
            }

            _latest = latest;
        }

        _events.Raise(TotalsReceived, this, latest);
    }

    private static DailyTotals Add(DailyTotals? totals, DailyTotalsReading reading)
    {
        // A late one of yesterday.
        if (totals is not null && reading.Day < totals.Day)
        {
            return totals;
        }

        var result = totals is not null && reading.Day == totals.Day ? totals : new DailyTotals { Day = reading.Day };
        double? value = double.IsNaN(reading.Value) ? null : reading.Value;
        return reading.Total switch
        {
            DailyTotal.Steps => result with { Steps = (int?)value },
            DailyTotal.Distance => result with { Distance = value },
            DailyTotal.FloorsClimbed => result with { FloorsClimbed = (int?)value },
            _ => result with { EnergyBurned = value },
        };
    }
}
