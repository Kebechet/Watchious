using Android;
using Android.App;
using Watchious.Essentials;
using Watchious.Health.Native;

namespace Watchious.Health.WearOS;

// The daily data types of Health Services' PassiveMonitoringClient through the module's Java API (platforms/WearOS/health).
internal sealed class WearOSDailyTotals(IRuntimePermissions permissions) : IDailyTotalsBackend
{
    private readonly WatchiousDailyTotals _totals = new(Application.Context);

    public async Task<IReadOnlyCollection<DailyTotal>> GetSupportedAsync()
    {
        var support = new TaskCompletionSource<IReadOnlyCollection<DailyTotal>>(TaskCreationOptions.RunContinuationsAsynchronously);
        _totals.GetSupported(new SupportCallback(support));
        return await support.Task;
    }

    // One permission for all of them.
    public async Task<bool> RequestPermissionAsync(IReadOnlyCollection<DailyTotal> totals, CancellationToken cancellationToken)
    {
        await permissions.RequestAsync([Manifest.Permission.ActivityRecognition], cancellationToken);
        return WearOSHealthBackend.IsGranted(Manifest.Permission.ActivityRecognition);
    }

    public Task StartAsync(IReadOnlyCollection<DailyTotal> totals, Action<DailyTotalsReading> received)
    {
        return WearOSHealthBackend.IsGranted(Manifest.Permission.ActivityRecognition)
            ? WearOSHealthBackend.Run(callback => _totals.Start([.. totals.Select(total => (int)total)], new Listener(received), callback))
            : throw new PermissionException("The user hasn't allowed the daily totals. Ask with IHealthService.Today.RequestPermission.");
    }

    public Task StopAsync()
    {
        return WearOSHealthBackend.Run(_totals.Stop);
    }

    private sealed class Listener(Action<DailyTotalsReading> received) : Java.Lang.Object, WatchiousDailyTotals.IListener
    {
        public void OnTotal(long daysSince1970, int total, double value)
        {
            var day = DateOnly.FromDateTime(DateTime.UnixEpoch).AddDays((int)daysSince1970);
            received(new DailyTotalsReading(day, (DailyTotal)total, value));
        }
    }

    private sealed class SupportCallback(TaskCompletionSource<IReadOnlyCollection<DailyTotal>> result)
        : Java.Lang.Object, WatchiousDailyTotals.ISupportCallback
    {
        public void OnResult(int[] totals, string? error)
        {
            if (error is null)
            {
                result.TrySetResult([.. totals.Select(total => (DailyTotal)total)]);
                return;
            }

            result.TrySetException(new InvalidOperationException(error));
        }
    }
}
