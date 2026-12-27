using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Health;

// The sums that HealthKit has for today, through the SwiftUI host (watchOS/DailyTotals.swift). run is HealthKitBackend.RunAsync, whose
// callback completes these calls too.
internal sealed partial class HealthKitDailyTotals : IDailyTotalsBackend
{
    // The registered instance, which the native callback (static by nature) reaches. The service is a singleton.
    private static HealthKitDailyTotals? _current;

    private readonly Func<Action<long>, Task<int>> _run;
    private readonly Func<HealthKitTypes, CancellationToken, Task> _askToRead;
    private readonly ILogger _logger;
    private volatile Action<DailyTotalsReading>? _received;

    public unsafe HealthKitDailyTotals(
        Func<Action<long>, Task<int>> run,
        Func<HealthKitTypes, CancellationToken, Task> askToRead,
        ILogger logger)
    {
        _run = run;
        _askToRead = askToRead;
        _logger = logger;
        _current = this;
        SetCallback(&OnTotal);
    }

    public Task<IReadOnlyCollection<DailyTotal>> GetSupportedAsync()
    {
        return Task.FromResult<IReadOnlyCollection<DailyTotal>>(Enum.GetValues<DailyTotal>());
    }

    // HealthKit doesn't tell the answer.
    public async Task<bool> RequestPermissionAsync(IReadOnlyCollection<DailyTotal> totals, CancellationToken cancellationToken)
    {
        var types = totals.Aggregate(HealthKitTypes.None, (types, total) => types | total switch
        {
            DailyTotal.Steps => HealthKitTypes.Steps,
            DailyTotal.Distance => HealthKitTypes.DistanceWalkingRunning,
            DailyTotal.FloorsClimbed => HealthKitTypes.FlightsClimbed,
            _ => HealthKitTypes.ActiveEnergy,
        });
        await _askToRead(types, cancellationToken);
        return true;
    }

    public async Task StartAsync(IReadOnlyCollection<DailyTotal> totals, Action<DailyTotalsReading> received)
    {
        _received = received;
        var bits = totals.Aggregate(0, (bits, total) => bits | 1 << (int)total);
        try
        {
            await _run(token => Start(bits, token));
        }
        catch (HealthKitException exception)
        {
            await StopAsync();
            throw exception.IsPermissionMissing
                ? new PermissionException(
                    $"The app hasn't asked the user for the daily totals. Ask with IHealthService.Today.RequestPermission. HealthKit: {exception.Message}")
                : exception;
        }
    }

    public Task StopAsync()
    {
        _received = null;
        return _run(Stop);
    }

    // The native callback must not let exceptions escape into Swift. day is the number yyyymmdd.
    [UnmanagedCallersOnly]
    private static void OnTotal(int day, int total, double value)
    {
        try
        {
            var date = new DateOnly(day / 10_000, day / 100 % 100, day % 100);
            _current?._received?.Invoke(new DailyTotalsReading(date, (DailyTotal)total, value));
        }
        catch (Exception exception)
        {
            _current?._logger.LogError(exception, "A HealthKit callback threw.");
        }
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_daily_totals_set_callback")]
    private static unsafe partial void SetCallback(delegate* unmanaged<int, int, double, void> onTotal);

    [LibraryImport("__Internal", EntryPoint = "watchious_daily_totals_start")]
    private static partial void Start(int bits, long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_daily_totals_stop")]
    private static partial void Stop(long token);
}
