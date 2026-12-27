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
    private readonly WatchEvents _events;
    private readonly IServiceProvider _services;
    private readonly ScreenMonitor _monitor;

    public HeartRateService(IHealthBackend backend, IAppLifecycle lifecycle, WatchEvents events, IServiceProvider services)
    {
        _backend = backend;
        _events = events;
        _services = services;
        _monitor = new ScreenMonitor(lifecycle, events, nameof(IHealthService.HeartRate), backend.HeartRate.StopAsync);
    }

    // How long a handler gets before its token is cancelled: the watch gives a closed app only a short time.
    public TimeSpan HandlerTime { get; set; } = TimeSpan.FromSeconds(8);

    public event EventHandler<HeartRateReading>? HeartRateReceived;

    public bool IsMonitoring => _monitor.IsOn;

    public Task Start()
    {
        return _backend.IsSupported
            ? _monitor.StartAsync(() => _backend.HeartRate.StartAsync(OnReceived))
            : throw new FeatureNotSupportedException($"{_backend.PlatformName} has no heart rate.");
    }

    public Task Stop()
    {
        return _monitor.StopAsync();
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
        _monitor.Dispose();
    }

    private void OnReceived(HeartRateSample sample)
    {
        if (_monitor.IsOn)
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
