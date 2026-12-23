using System.Text.Json;
using System.Text.Json.Serialization;

namespace Watchious.Essentials;

internal sealed record ScheduledBackgroundTask(BackgroundTaskRequest Request, DateTimeOffset DueTime);

// The background tasks that wait for their time, in a JSON file in the app's own data folder. For watchOS, which wakes an app
// for one refresh at a time and doesn't know the app's tasks; on Wear OS JobScheduler keeps them. A file that can't be read
// counts as empty.
internal sealed class BackgroundTaskSchedule(string path)
{
    private readonly Lock _lock = new();

    public void Add(BackgroundTaskRequest request, DateTimeOffset now)
    {
        lock (_lock)
        {
            var tasks = Load();
            if (request.Repeats && tasks.Any(task => task.Request == request))
            {
                return;
            }

            Save([.. tasks.Where(task => task.Request.Id != request.Id), new ScheduledBackgroundTask(request, now + request.After)]);
        }
    }

    public void Remove(string id)
    {
        lock (_lock)
        {
            Save([.. Load().Where(task => task.Request.Id != id)]);
        }
    }

    public DateTimeOffset? FindNextDueTime()
    {
        lock (_lock)
        {
            return Load().Min(task => (DateTimeOffset?)task.DueTime);
        }
    }

    // The ids of the tasks to run now. One that repeats gets its next time, and one that lacks the network or the charger stays
    // due.
    public IReadOnlyList<string> TakeDue(DateTimeOffset now, bool hasNetwork, bool isCharging)
    {
        lock (_lock)
        {
            var tasks = Load();
            var due = tasks.Where(task => task.DueTime <= now
                && (hasNetwork || !task.Request.RequiresNetwork)
                && (isCharging || !task.Request.RequiresCharging)).ToList();
            if (due.Count > 0)
            {
                var repeating = due.Where(task => task.Request.Repeats).Select(task => task with { DueTime = now + task.Request.After });
                Save([.. tasks.Except(due), .. repeating]);
            }

            return [.. due.Select(task => task.Request.Id)];
        }
    }

    private List<ScheduledBackgroundTask> Load()
    {
        try
        {
            return File.Exists(path)
                ? JsonSerializer.Deserialize(File.ReadAllBytes(path), BackgroundTaskScheduleJsonContext.Default.ListScheduledBackgroundTask) ?? []
                : [];
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    // Written next to it first, so that a watch that loses power meanwhile keeps the old list.
    private void Save(List<ScheduledBackgroundTask> tasks)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var newPath = path + ".new";
        File.WriteAllBytes(newPath, JsonSerializer.SerializeToUtf8Bytes(tasks, BackgroundTaskScheduleJsonContext.Default.ListScheduledBackgroundTask));
        File.Move(newPath, path, overwrite: true);
    }
}

[JsonSerializable(typeof(List<ScheduledBackgroundTask>))]
internal sealed partial class BackgroundTaskScheduleJsonContext : JsonSerializerContext;
