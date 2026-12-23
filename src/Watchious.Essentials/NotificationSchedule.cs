using System.Text.Json;
using System.Text.Json.Serialization;

namespace Watchious.Essentials;

// The notifications that wait for their time, in a JSON file in the app's own data folder, so that they outlive the
// process and a restart of the watch. For Wear OS, whose alarms don't; watchOS keeps its notifications itself. Whoever
// takes a notification out shows it, so an alarm that comes twice shows it once. A file that can't be read counts as empty.
internal sealed class NotificationSchedule(string path)
{
    private readonly Lock _lock = new();

    public IReadOnlyList<LocalNotification> GetAll()
    {
        lock (_lock)
        {
            return Load();
        }
    }

    // Replaces the one with the same Id.
    public void Add(LocalNotification notification)
    {
        lock (_lock)
        {
            Save([.. Load().Where(other => other.Id != notification.Id), notification]);
        }
    }

    public LocalNotification? Take(int id)
    {
        lock (_lock)
        {
            var notifications = Load();
            var notification = notifications.FirstOrDefault(candidate => candidate.Id == id);
            if (notification is not null)
            {
                Save([.. notifications.Where(other => other.Id != id)]);
            }

            return notification;
        }
    }

    public IReadOnlyList<LocalNotification> TakeAll()
    {
        lock (_lock)
        {
            var notifications = Load();
            Save([]);
            return notifications;
        }
    }

    private List<LocalNotification> Load()
    {
        try
        {
            return File.Exists(path)
                ? JsonSerializer.Deserialize(File.ReadAllBytes(path), NotificationScheduleJsonContext.Default.ListLocalNotification) ?? []
                : [];
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    // Written next to it first, so that a watch that loses power meanwhile keeps the old list.
    private void Save(List<LocalNotification> notifications)
    {
        if (notifications.Count == 0)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var newPath = path + ".new";
        File.WriteAllBytes(newPath, JsonSerializer.SerializeToUtf8Bytes(notifications, NotificationScheduleJsonContext.Default.ListLocalNotification));
        File.Move(newPath, path, overwrite: true);
    }
}

// ⚠️ A property that a file lacks, from an older version of the app, reads as its type's default: the generated code skips
// the initializer of an init property (NotificationScheduleTests.FileOfAnOlderVersion_GetsTheDefaults).
[JsonSerializable(typeof(List<LocalNotification>))]
internal sealed partial class NotificationScheduleJsonContext : JsonSerializerContext;
