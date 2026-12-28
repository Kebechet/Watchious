using Watchious.Essentials;

namespace Watchious.Samples.Counter;

// A reminder whose actions run also while the app is closed, so what they did is kept in the preferences.
public sealed class Reminders(ILocalNotifications notifications, IPreferences preferences) : INotificationHandler
{
    public const string CategoryId = "reminder";
    public const string Done = "done";
    public const string Snooze = "snooze";
    public const string Reply = "reply";
    public const string Open = "open";
    public const string SetKey = "set";

    private const int NotificationId = 10;
    private const string LastResponseKey = "sample_reminder";
    private const string RepsKey = "sample_reps";

    public string? LastResponse => preferences.Get(LastResponseKey, (string?)null);

    // How many the user wants to do in the next set.
    public int Reps
    {
        get => preferences.Get(RepsKey, 10);
        set => preferences.Set(RepsKey, value);
    }

    public Task ScheduleAsync(int set)
    {
        return notifications.ShowAsync(new LocalNotification(NotificationId, "Next set", $"Set {set} is up", DateTimeOffset.Now.AddSeconds(10))
        {
            Route = Routes.Summary(count: set),
            CategoryId = CategoryId,
            Data = new Dictionary<string, string> { [SetKey] = set.ToString() },
        });
    }

    public Task OnTappedAsync(NotificationTappedEventArgs notification)
    {
        if (notification.Id == NotificationId)
        {
            Save("tapped", notification.Data);
        }

        return Task.CompletedTask;
    }

    public async Task OnActionAsync(NotificationActionEventArgs action)
    {
        Save(action.Text is null ? action.ActionId : $"{action.ActionId} \"{action.Text}\"", action.Data);
        if (action.ActionId == Snooze)
        {
            await ScheduleAsync(int.Parse(action.Data[SetKey]));
        }
    }

    private void Save(string response, IReadOnlyDictionary<string, string> data)
    {
        preferences.Set(LastResponseKey, $"set {data[SetKey]} {response} at {DateTime.Now:HH:mm:ss}");
    }
}
