using Watchious.Essentials;

namespace Watchious.Testing;

// One that the app shows on the watch (ILocalNotifications).
public sealed class TestNotification
{
    private readonly TestWatch _watch;

    internal TestNotification(TestWatch watch, LocalNotification notification)
    {
        _watch = watch;
        Notification = notification;
    }

    // As the app sent it.
    public LocalNotification Notification { get; }

    // The user opens it: the app's INotificationHandler runs, and the notification's Route opens.
    public Task TapAsync()
    {
        return _watch.AnswerNotificationAsync(Notification.Id, null, null);
    }

    // The user picks one of its actions, by the NotificationAction's Id, and writes a text for one that asks for it.
    public Task ChooseAsync(string actionId, string? text = null)
    {
        ArgumentNullException.ThrowIfNull(actionId);
        return _watch.AnswerNotificationAsync(Notification.Id, actionId, text);
    }
}
