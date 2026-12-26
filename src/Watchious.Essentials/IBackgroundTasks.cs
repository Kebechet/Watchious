namespace Watchious.Essentials;

/// <summary>Work the app does while it is closed, such as syncing.</summary>
/// <remarks>
/// The watch decides when: it waits for a good moment, and gives the app only a little time, often no more than a few seconds.
/// Never for something the user waits for.
/// </remarks>
public interface IBackgroundTasks
{
    /// <summary>Whether this device can run the app's background tasks. True on both watches, false in the preview.</summary>
    bool IsSupported { get; }

    /// <summary>Asks the watch to run a task that was added with builder.AddBackgroundTask.</summary>
    /// <remarks>
    /// It replaces an earlier request with the same Id, except that repeating the request of a task that already repeats
    /// changes nothing, so an app can make it at every start.
    /// </remarks>
    /// <param name="request">Which task, and when.</param>
    void Schedule(BackgroundTaskRequest request);

    /// <summary>Takes a scheduled task back. Does nothing when there is none with this id.</summary>
    /// <param name="id">The id that the task was scheduled with.</param>
    void Cancel(string id);
}

/// <summary>
/// When a background task runs: at the earliest After this much time, or with Repeats about once in each such period.
/// </summary>
/// <param name="Id">The id that the task was added with.</param>
/// <param name="After">How long the watch waits at least.</param>
public sealed record BackgroundTaskRequest(string Id, TimeSpan After)
{
    /// <summary>Whether the task runs again and again.</summary>
    /// <remarks>
    /// Needs an After of at least 15 minutes. watchOS allows about four runs an hour to an app with a complication on the watch
    /// face, and fewer to others.
    /// </remarks>
    public bool Repeats { get; init; }

    /// <summary>Whether the task waits for a network connection.</summary>
    public bool RequiresNetwork { get; init; }

    /// <summary>Whether the task waits until the watch is on its charger.</summary>
    public bool RequiresCharging { get; init; }
}

/// <summary>The work of a background task.</summary>
/// <remarks>
/// <code>
/// builder.AddBackgroundTask&lt;SyncTask&gt;("sync");
/// </code>
/// It gets the app's services through its constructor and runs without a page, on a thread pool thread. The token is cancelled
/// when the watch wants the app to stop. One that throws is reported like any other error and isn't tried again before its next
/// time.
/// </remarks>
public interface IBackgroundTask
{
    /// <summary>Does the work.</summary>
    /// <param name="cancellationToken">The watch wants the task to stop: its time is up.</param>
    /// <returns>A task that ends with the work.</returns>
    Task RunAsync(CancellationToken cancellationToken);
}
