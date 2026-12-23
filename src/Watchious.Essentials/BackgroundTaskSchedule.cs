using System.Text.Json.Serialization;

namespace Watchious.Essentials;

internal sealed record ScheduledBackgroundTask(BackgroundTaskRequest Request, DateTimeOffset DueTime);

// The background tasks that wait for their time, in a JSON file in the app's own data folder. For watchOS, which wakes an app
// for one refresh at a time and doesn't know the app's tasks; on Wear OS JobScheduler keeps them.
internal sealed class BackgroundTaskSchedule(string path)
{
    private readonly Lock _lock = new();
    private readonly JsonListFile<ScheduledBackgroundTask> _file = new(path, BackgroundTaskScheduleJsonContext.Default.ListScheduledBackgroundTask);

    public void Add(BackgroundTaskRequest request, DateTimeOffset now)
    {
        lock (_lock)
        {
            var tasks = _file.Load();
            if (request.Repeats && tasks.Any(task => task.Request == request))
            {
                return;
            }

            _file.Save([.. tasks.Where(task => task.Request.Id != request.Id), new ScheduledBackgroundTask(request, now + request.After)]);
        }
    }

    public void Remove(string id)
    {
        lock (_lock)
        {
            _file.Save([.. _file.Load().Where(task => task.Request.Id != id)]);
        }
    }

    public DateTimeOffset? FindNextDueTime()
    {
        lock (_lock)
        {
            return _file.Load().Min(task => (DateTimeOffset?)task.DueTime);
        }
    }

    // The ids of the tasks to run now. One that repeats gets its next time, and one that lacks the network or the charger stays
    // due.
    public IReadOnlyList<string> TakeDue(DateTimeOffset now, bool hasNetwork, bool isCharging)
    {
        lock (_lock)
        {
            var tasks = _file.Load();
            var due = tasks.Where(task => task.DueTime <= now
                && (hasNetwork || !task.Request.RequiresNetwork)
                && (isCharging || !task.Request.RequiresCharging)).ToList();
            if (due.Count > 0)
            {
                var repeating = due.Where(task => task.Request.Repeats).Select(task => task with { DueTime = now + task.Request.After });
                _file.Save([.. tasks.Except(due), .. repeating]);
            }

            return [.. due.Select(task => task.Request.Id)];
        }
    }
}

[JsonSerializable(typeof(List<ScheduledBackgroundTask>))]
internal sealed partial class BackgroundTaskScheduleJsonContext : JsonSerializerContext;
