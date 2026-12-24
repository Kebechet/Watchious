using Kebechet.Types.Health.Constants;
using Kebechet.Types.Health.Models.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Watchious.Essentials;

namespace Watchious.Health;

// What each platform implements under HeartRateService.
internal interface IHeartRateBackend
{
    // Throws as IHeartRateService.Start does. The readings come on any thread.
    Task StartAsync(Action<HeartRateSample> received);

    Task StopAsync();

    // Until the watch says otherwise, also after the app is gone. The watch may stop the app once received completes. Does nothing
    // while the user hasn't allowed it, and throws InvalidOperationException, with what to add, when the project doesn't declare it.
    Task StartInBackgroundAsync(Func<IReadOnlyList<HeartRateSample>, Task> received);
}

internal readonly record struct HeartRateSample(double BeatsPerMinute, DateTimeOffset Time, bool IsLive);

internal sealed class HeartRateService : IHeartRateService, IDisposable
{
    private readonly IHealthBackend _backend;
    private readonly IAppLifecycle _lifecycle;
    private readonly WatchEvents _events;
    private readonly IServiceProvider _services;
    // One change at a time: the app's calls, and the app leaving the screen or coming back.
    private readonly SemaphoreSlim _changes = new(1, 1);
    private volatile bool _isMonitoring;
    private bool _isMeasuring;

    public HeartRateService(IHealthBackend backend, IAppLifecycle lifecycle, WatchEvents events, IServiceProvider services)
    {
        _backend = backend;
        _lifecycle = lifecycle;
        _events = events;
        _services = services;
        _lifecycle.StateChanged += OnAppStateChanged;
    }

    // How long a handler gets before its token is cancelled: the watch gives a closed app only a short time.
    public TimeSpan HandlerTime { get; set; } = TimeSpan.FromSeconds(8);

    public event EventHandler<HeartRateReading>? HeartRateReceived;

    public bool IsMonitoring => _isMonitoring;

    public async Task Start()
    {
        if (!_backend.IsSupported)
        {
            throw new FeatureNotSupportedException($"{_backend.PlatformName} has no heart rate.");
        }

        await _changes.WaitAsync();
        try
        {
            if (_isMonitoring)
            {
                throw new InvalidOperationException("The heart rate is already monitored; call Stop first.");
            }

            await MeasureAsync();
        }
        finally
        {
            _changes.Release();
        }
    }

    public async Task Stop()
    {
        await _changes.WaitAsync();
        try
        {
            _isMonitoring = false;
            await StopMeasuringAsync();
        }
        finally
        {
            _changes.Release();
        }
    }

    // For the IHeartRateHandlers. The user may allow it only later, so this runs again after each request for permissions.
    public Task FollowInBackgroundAsync()
    {
        var hasHandlers = _services.GetRequiredService<IServiceProviderIsService>().IsService(typeof(IHeartRateHandler));
        return hasHandlers && _backend.IsSupported
            ? _events.RunAsync(() => _backend.HeartRate.StartInBackgroundAsync(OnReceivedInBackgroundAsync), nameof(IHeartRateHandler))
            : Task.CompletedTask;
    }

    // What it registered for the background stays: the watch starts the app for it.
    public void Dispose()
    {
        _lifecycle.StateChanged -= OnAppStateChanged;
        _ = _events.RunAsync(Stop, nameof(IHealthService.HeartRate));
    }

    // Called with _changes, as is StopMeasuringAsync.
    private async Task MeasureAsync()
    {
        var wasMonitoring = _isMonitoring;
        // Before the first reading, which can come before StartAsync completes.
        _isMonitoring = true;
        try
        {
            await _backend.HeartRate.StartAsync(OnReceived);
            _isMeasuring = true;
        }
        catch
        {
            _isMonitoring = wasMonitoring;
            throw;
        }
    }

    private async Task StopMeasuringAsync()
    {
        if (_isMeasuring)
        {
            _isMeasuring = false;
            await _backend.HeartRate.StopAsync();
        }
    }

    private void OnAppStateChanged(object? sender, AppStateChangedEventArgs args)
    {
        if (_isMonitoring)
        {
            _ = _events.RunAsync(FollowScreenAsync, nameof(IHealthService.HeartRate));
        }
    }

    // Google asks an app to measure only while the user looks at it:
    // https://developer.android.com/health-and-fitness/health-services/health-services-measure-client
    private async Task FollowScreenAsync()
    {
        await _changes.WaitAsync();
        try
        {
            var isOnScreen = _lifecycle.State != AppState.Background;
            if (!isOnScreen)
            {
                await StopMeasuringAsync();
            }
            else if (_isMonitoring && !_isMeasuring)
            {
                await MeasureAsync();
            }
        }
        finally
        {
            _changes.Release();
        }
    }

    private void OnReceived(HeartRateSample sample)
    {
        if (_isMonitoring)
        {
            _events.Raise(HeartRateReceived, this, new HeartRateReading(ToDto(_backend, sample.BeatsPerMinute, sample.Time), sample.IsLive));
        }
    }

    private Task OnReceivedInBackgroundAsync(IReadOnlyList<HeartRateSample> samples)
    {
        IReadOnlyList<HeartRateDto> heartRates = [.. samples.Select(sample => ToDto(_backend, sample.BeatsPerMinute, sample.Time))];
        return _events.RunHandlersAsync<IHeartRateHandler>(
            _services,
            HandlerTime,
            $"{nameof(IHeartRateHandler)}.{nameof(IHeartRateHandler.OnHeartRatesReceivedAsync)}",
            (handler, cancellationToken) => handler.OnHeartRatesReceivedAsync(heartRates, cancellationToken));
    }

    public static HeartRateDto ToDto(IHealthBackend backend, double beatsPerMinute, DateTimeOffset time)
    {
        return new HeartRateDto
        {
            Id = Guid.NewGuid().ToString(),
            DataSdk = backend.DataSdk,
            DataOrigin = backend.DataOrigin,
            Timestamp = time,
            BeatsPerMinute = beatsPerMinute,
            Unit = Units.BeatsPerMinute,
        };
    }
}
