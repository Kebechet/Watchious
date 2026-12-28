using Kebechet.Types.Health.Enums;
using Watchious.Essentials;

namespace Watchious.Health;

// What the user of the preview's and live mode's watch did today: something before the app started, and since then what the page has
// them do (ISimulatedWatch).
internal sealed class SimulatedDailyTotals(ISimulatedWatch watch) : IDailyTotalsBackend, IDisposable
{
    private const double EarlierSteps = 3_000;
    private const double EarlierDistance = 2_100;
    private const double EarlierFloors = 4;
    // In kilocalories, for a step and, on Wear OS, for a minute without any activity.
    public const double StepEnergy = 0.04;
    private const double BasalRate = 1.2;

    private static readonly TimeSpan CountInterval = TimeSpan.FromSeconds(1);

    private readonly Lock _lock = new();
    private IDisposable? _counting;

    public static double GetSteps(ISimulatedWatch watch)
    {
        return Math.Floor(EarlierSteps + watch.ReadUser().Steps);
    }

    public Task<IReadOnlyCollection<DailyTotal>> GetSupportedAsync()
    {
        return Task.FromResult<IReadOnlyCollection<DailyTotal>>(Enum.GetValues<DailyTotal>());
    }

    // An Apple Watch asks for each, and doesn't tell the answer.
    public Task<bool> RequestPermissionAsync(IReadOnlyCollection<DailyTotal> totals, CancellationToken cancellationToken)
    {
        foreach (var access in totals.Select(ToAccess).Distinct())
        {
            watch.Ask(access);
        }

        return Task.FromResult(watch.IsAppleWatch || watch.IsAllowed(SimulatedHealthBackend.WorkoutAccess) == true);
    }

    public Task StartAsync(IReadOnlyCollection<DailyTotal> totals, Action<DailyTotalsReading> received)
    {
        var isAllowed = totals.Select(total => watch.IsAllowed(ToAccess(total))).ToList();
        if (isAllowed.Contains(null) || !watch.IsAppleWatch && isAllowed.Contains(false))
        {
            throw new PermissionException("The user hasn't allowed the daily totals. Ask with IHealthService.Today.RequestPermission.");
        }

        lock (_lock)
        {
            _counting?.Dispose();
            _counting = watch.Every(watch.IsAppleWatch ? SimulatedHealthBackend.RecordInterval : CountInterval, () => Report(totals, received));
        }

        Report(totals, received);
        return Task.CompletedTask;
    }

    public Task StopAsync()
    {
        Dispose();
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _counting?.Dispose();
            _counting = null;
        }
    }

    private void Report(IReadOnlyCollection<DailyTotal> totals, Action<DailyTotalsReading> received)
    {
        var user = watch.ReadUser();
        var now = watch.Clock.GetLocalNow();
        var steps = EarlierSteps + user.Steps;
        foreach (var total in totals)
        {
            received(new DailyTotalsReading(DateOnly.FromDateTime(now.DateTime), total, total switch
            {
                _ when watch.IsAllowed(ToAccess(total)) != true => double.NaN,
                DailyTotal.Steps => Math.Floor(steps),
                DailyTotal.Distance => EarlierDistance + user.Distance,
                DailyTotal.FloorsClimbed => EarlierFloors,
                _ => steps * StepEnergy + (watch.IsAppleWatch ? 0 : BasalRate * now.TimeOfDay.TotalMinutes),
            }));
        }
    }

    // By the names that IHealthService.RequestPermissions uses for the same.
    private string ToAccess(DailyTotal total)
    {
        if (!watch.IsAppleWatch)
        {
            return SimulatedHealthBackend.WorkoutAccess;
        }

        return total switch
        {
            DailyTotal.Steps => nameof(HealthDataType.Steps),
            DailyTotal.EnergyBurned => nameof(HealthDataType.ActiveCaloriesBurned),
            _ => total.ToString(),
        };
    }
}
