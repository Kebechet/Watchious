namespace Watchious.Essentials;

// The app's background tasks, from builder.AddBackgroundTask.
internal sealed class BackgroundTaskRegistry
{
    private static readonly TimeSpan ShortestPeriod = TimeSpan.FromMinutes(15);

    private readonly Dictionary<string, Func<IServiceProvider, IBackgroundTask>> _tasks = [];

    public void Add(string id, Func<IServiceProvider, IBackgroundTask> create)
    {
        if (!_tasks.TryAdd(id, create))
        {
            throw new ArgumentException($"There is already a background task '{id}'.", nameof(id));
        }
    }

    public Func<IServiceProvider, IBackgroundTask>? Find(string id)
    {
        return _tasks.GetValueOrDefault(id);
    }

    public void ThrowIfInvalid(BackgroundTaskRequest request)
    {
        if (!_tasks.ContainsKey(request.Id))
        {
            throw new ArgumentException($"There is no background task '{request.Id}'. Add it with builder.AddBackgroundTask.");
        }

        if (request.Repeats && request.After < ShortestPeriod)
        {
            throw new ArgumentException("A background task can repeat every 15 minutes at the most.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(request.After, TimeSpan.Zero);
    }
}
