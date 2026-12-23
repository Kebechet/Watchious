namespace Watchious.Essentials;

// Work the app does while it is closed, such as syncing. The watch decides when: it waits for a good moment, and gives the
// app only a little time, often no more than a few seconds. Never for something the user waits for.
public interface IBackgroundTasks
{
    bool IsSupported { get; }

    // For a task added with builder.AddBackgroundTask. It replaces an earlier request with the same Id, except that repeating
    // the request of a task that already repeats changes nothing, so an app can make it at every start.
    void Schedule(BackgroundTaskRequest request);

    void Cancel(string id);
}

// Runs at the earliest After this much time, or with Repeats about once in each such period.
public sealed record BackgroundTaskRequest(string Id, TimeSpan After)
{
    // Needs an After of at least 15 minutes. watchOS allows about four runs an hour to an app with a complication on the
    // watch face, and fewer to others.
    public bool Repeats { get; init; }

    public bool RequiresNetwork { get; init; }

    public bool RequiresCharging { get; init; }
}

// The work itself:
//     builder.AddBackgroundTask<SyncTask>("sync");
// It gets the app's services through its constructor and runs without a page, on a thread pool thread. The token is cancelled
// when the watch wants the app to stop. One that throws is reported like any other error and isn't tried again before its next
// time.
public interface IBackgroundTask
{
    Task RunAsync(CancellationToken cancellationToken);
}
