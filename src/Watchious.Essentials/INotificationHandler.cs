namespace Watchious.Essentials;

// Runs when the user taps a notification or one of its actions, also when that starts the app. An action without OpensApp
// runs it without a screen, for which the watch gives the app a few seconds:
//     builder.Services.AddSingleton<INotificationHandler, Reminders>();
// A page that only wants to know while it is shown uses the events of ILocalNotifications instead. Called on a thread pool
// thread.
public interface INotificationHandler
{
    // A notification's Route opens by itself.
    Task OnTappedAsync(NotificationTappedEventArgs notification)
    {
        return Task.CompletedTask;
    }

    Task OnActionAsync(NotificationActionEventArgs action)
    {
        return Task.CompletedTask;
    }
}

public sealed class NotificationTappedEventArgs(int id, IReadOnlyDictionary<string, string> data) : EventArgs
{
    public int Id { get; } = id;

    // LocalNotification.Data, empty for a notification without any.
    public IReadOnlyDictionary<string, string> Data { get; } = data;
}

public sealed class NotificationActionEventArgs(int id, string actionId, string? text, IReadOnlyDictionary<string, string> data) : EventArgs
{
    public int Id { get; } = id;

    public string ActionId { get; } = actionId;

    // What the user typed, dictated or chose, for an action with a TextInput.
    public string? Text { get; } = text;

    public IReadOnlyDictionary<string, string> Data { get; } = data;
}
