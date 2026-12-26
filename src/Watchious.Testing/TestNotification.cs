using Watchious.Essentials;

namespace Watchious.Testing;

/// <summary>A notification that the app shows on the watch (ILocalNotifications).</summary>
public sealed class TestNotification
{
    private readonly TestWatch _watch;

    internal TestNotification(TestWatch watch, LocalNotification notification)
    {
        _watch = watch;
        Notification = notification;
    }

    /// <summary>The notification as the app sent it.</summary>
    public LocalNotification Notification { get; }

    /// <summary>The user opens it: the app's INotificationHandler runs, and the notification's Route opens.</summary>
    /// <returns>Completes once the app has handled it.</returns>
    public Task TapAsync()
    {
        return _watch.AnswerNotificationAsync(Notification.Id, null, null);
    }

    /// <summary>The user picks one of its actions, and writes a text for one that asks for it.</summary>
    /// <param name="actionId">The NotificationAction's Id.</param>
    /// <param name="text">What the user writes.</param>
    /// <returns>Completes once the app has handled it.</returns>
    public Task ChooseAsync(string actionId, string? text = null)
    {
        ArgumentNullException.ThrowIfNull(actionId);
        return _watch.AnswerNotificationAsync(Notification.Id, actionId, text);
    }
}
