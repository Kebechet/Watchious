using Watchious.Essentials;

namespace Watchious.Samples.Counter;

// Stands for a sync with a server: notes when it ran.
public sealed class SyncTask(IPreferences preferences) : IBackgroundTask
{
    public const string Id = "sync";

    private const string RunsKey = "sample_sync_runs";

    public static string GetRuns(IPreferences preferences)
    {
        return preferences.Get(RunsKey, "never")!;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
        var earlierRuns = preferences.Get(RunsKey, "")!.Split(' ', StringSplitOptions.RemoveEmptyEntries).TakeLast(4);
        preferences.Set(RunsKey, string.Join(' ', [.. earlierRuns, DateTime.Now.ToString("HH:mm:ss")]));
    }
}
