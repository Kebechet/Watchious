using Watchious.Essentials;
using Watchious.Hosting;

namespace Watchious.Hosts.watchOS.Essentials;

internal sealed class WatchOSBackgroundTasks(BackgroundTaskRegistry registry) : IBackgroundTasks
{
    public bool IsSupported => true;

    public void Schedule(BackgroundTaskRequest request)
    {
        registry.ThrowIfInvalid(request);
        WatchOSBackgroundRefresh.Schedule.Add(request, DateTimeOffset.UtcNow);
        WatchOSBackgroundRefresh.Request(TimeSpan.Zero);
    }

    public void Cancel(string id)
    {
        WatchOSBackgroundRefresh.Schedule.Remove(id);
    }
}

// Asks watchOS to wake the app when the next task is due, and runs what is due then. watchOS ignores a refresh that comes while
// the app is on the screen, so the app asks again each time it leaves it.
internal static class WatchOSBackgroundRefresh
{
    // A task that is due but lacks the network or the charger isn't worth more of the app's few refreshes.
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(15);

    private static CancellationTokenSource _cancellation = new();

    public static BackgroundTaskSchedule Schedule { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Watchious", "background-tasks.json"));

    public static WatchiousApp? App { get; set; }

    public static void Request(TimeSpan minimumDelay)
    {
        var dueTime = Schedule.FindNextDueTime();
        if (dueTime is not null)
        {
            var delay = dueTime.Value - DateTimeOffset.UtcNow;
            WatchOSNative.BackgroundRequestRefresh(Math.Max(delay.TotalSeconds, minimumDelay.TotalSeconds));
        }
    }

    // watchOS may suspend the app once the host knows that the work is done, so that comes last, whatever happens. The next
    // refresh is asked for first, in case the app doesn't get to the end.
    public static async Task RunAsync(long token)
    {
        try
        {
            var cancellation = new CancellationTokenSource();
            Interlocked.Exchange(ref _cancellation, cancellation);
            var hasNetwork = new WatchOSConnectivity().NetworkAccess == NetworkAccess.Internet;
            var isCharging = WatchOSBattery.Read().State is BatteryState.Charging or BatteryState.Full;
            var ids = Schedule.TakeDue(DateTimeOffset.UtcNow, hasNetwork, isCharging);
            Request(RetryDelay);
            if (App is not null)
            {
                await Task.WhenAll(ids.Select(id => RunAsync(App, id, cancellation.Token)));
            }
        }
        catch (Exception exception)
        {
            App?.ReportError(exception);
        }
        finally
        {
            WatchOSNative.WorkDone(token);
        }
    }

    public static void Cancel()
    {
        Volatile.Read(ref _cancellation).Cancel();
    }

    private static async Task RunAsync(WatchiousApp app, string id, CancellationToken cancellationToken)
    {
        var isKnown = await app.RunBackgroundTaskAsync(id, cancellationToken);
        if (!isKnown)
        {
            Schedule.Remove(id);
        }
    }
}
