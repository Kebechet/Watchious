using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Health;

// The heart rates that HealthKit has, through the SwiftUI host (watchOS/HeartRate.swift). run is HealthKitBackend.RunAsync, whose
// callback completes these calls too.
internal sealed partial class HealthKitHeartRate : IHeartRateBackend
{
    // The registered instance, which the native callbacks (static by nature) reach. The service is a singleton.
    private static HealthKitHeartRate? _current;

    private readonly Func<Action<long>, Task<int>> _run;
    private readonly ILogger _logger;
    private volatile Action<MeasuredHeartRate>? _received;
    private volatile Func<IReadOnlyList<MeasuredHeartRate>, Task>? _receivedInBackground;

    public unsafe HealthKitHeartRate(Func<Action<long>, Task<int>> run, ILogger logger)
    {
        _run = run;
        _logger = logger;
        _current = this;
        SetCallbacks(&OnHeartRates, &OnBackgroundHeartRates);
    }

    public async Task StartAsync(Action<MeasuredHeartRate> received)
    {
        _received = received;
        try
        {
            await _run(Start);
        }
        catch (HealthKitException exception) when (exception.IsPermissionMissing)
        {
            throw new PermissionException(
                $"The app hasn't asked the user for the heart rate. Ask with IHealthService.RequestPermissions and HealthDataType.HeartRate. HealthKit: {exception.Message}");
        }
    }

    public Task StopAsync()
    {
        _received = null;
        return _run(Stop);
    }

    public async Task StartInBackgroundAsync(Func<IReadOnlyList<MeasuredHeartRate>, Task> received)
    {
        _receivedInBackground = received;
        try
        {
            await _run(StartInBackground);
        }
        catch (HealthKitException exception) when (exception.IsPermissionMissing)
        {
            // What HealthKit says without the entitlement:
            // https://developer.apple.com/documentation/healthkit/hkhealthstore/enablebackgrounddelivery(for:frequency:withcompletion:)
            throw new InvalidOperationException(
                "To get heart rates in the background (AddHeartRateHandler), the app's project needs <WatchiousEntitlement Include=\"HealthKitBackgroundDelivery\" />.",
                exception);
        }
    }

    // Numbers in pairs: the beats per minute, and when in seconds since 1970.
    private static unsafe List<MeasuredHeartRate> Decode(double* numbers, int count, bool isLive)
    {
        var samples = new List<MeasuredHeartRate>(count / 2);
        for (var i = 0; i + 1 < count; i += 2)
        {
            samples.Add(new MeasuredHeartRate(numbers[i], DateTimeOffset.FromUnixTimeMilliseconds((long)(numbers[i + 1] * 1000)), isLive));
        }

        return samples;
    }

    // watchOS may suspend the app once the host knows that the work is done, so that comes last, whatever happens.
    private async Task HandleAsync(long token, List<MeasuredHeartRate> samples)
    {
        try
        {
            await (_receivedInBackground?.Invoke(samples) ?? Task.CompletedTask);
        }
        finally
        {
            WorkDone(token);
        }
    }

    // The native callbacks must not let exceptions escape into Swift.
    [UnmanagedCallersOnly]
    private static unsafe void OnHeartRates(double* numbers, int count, int isLive)
    {
        try
        {
            foreach (var sample in Decode(numbers, count, isLive != 0))
            {
                _current?._received?.Invoke(sample);
            }
        }
        catch (Exception exception)
        {
            _current?._logger.LogError(exception, "A HealthKit callback threw.");
        }
    }

    [UnmanagedCallersOnly]
    private static unsafe void OnBackgroundHeartRates(long token, double* numbers, int count)
    {
        var samples = Decode(numbers, count, isLive: false);
        Task.Run(() => _current!.HandleAsync(token, samples));
    }

    // The readings for a page, with whether they are live, and those for the handlers, with a token for WorkDone.
    [LibraryImport("__Internal", EntryPoint = "watchious_heart_rate_set_callbacks")]
    private static unsafe partial void SetCallbacks(
        delegate* unmanaged<double*, int, int, void> onHeartRates,
        delegate* unmanaged<long, double*, int, void> onBackgroundHeartRates);

    [LibraryImport("__Internal", EntryPoint = "watchious_heart_rate_start")]
    private static partial void Start(long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_heart_rate_stop")]
    private static partial void Stop(long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_heart_rate_start_in_background")]
    private static partial void StartInBackground(long token);

    // platforms/watchOS/Host/PendingWork.swift
    [LibraryImport("__Internal", EntryPoint = "watchious_work_done")]
    private static partial void WorkDone(long token);
}
