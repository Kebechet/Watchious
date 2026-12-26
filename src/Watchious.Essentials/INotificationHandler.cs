namespace Watchious.Essentials;

/// <summary>Runs when the user taps a notification or one of its actions, also when that starts the app.</summary>
/// <remarks>
/// An action without OpensApp runs it without a screen, for which the watch gives the app a few seconds:
/// <code>
/// builder.Services.AddSingleton&lt;INotificationHandler, Reminders&gt;();
/// </code>
/// A page that only wants to know while it is shown uses the events of ILocalNotifications instead. Called on a thread pool
/// thread.
/// </remarks>
public interface INotificationHandler
{
    /// <summary>The user tapped a notification. Its Route opens by itself.</summary>
    /// <param name="notification">Which one.</param>
    /// <returns>A task that ends with the app's work.</returns>
    Task OnTappedAsync(NotificationTappedEventArgs notification)
    {
        return Task.CompletedTask;
    }

    /// <summary>The user tapped an action of a notification.</summary>
    /// <param name="action">Which one, and what the user wrote.</param>
    /// <returns>A task that ends with the app's work.</returns>
    Task OnActionAsync(NotificationActionEventArgs action)
    {
        return Task.CompletedTask;
    }
}

/// <summary>Which notification the user tapped.</summary>
/// <param name="id">The notification's Id.</param>
/// <param name="data">The notification's Data.</param>
public sealed class NotificationTappedEventArgs(int id, IReadOnlyDictionary<string, string> data) : EventArgs
{
    /// <summary>The notification's Id.</summary>
    public int Id { get; } = id;

    /// <summary>The notification's Data, empty for a notification without any.</summary>
    public IReadOnlyDictionary<string, string> Data { get; } = data;
}

/// <summary>Which action the user tapped.</summary>
/// <param name="id">The notification's Id.</param>
/// <param name="actionId">The action's Id.</param>
/// <param name="text">What the user wrote, for an action with a TextInput.</param>
/// <param name="data">The notification's Data.</param>
public sealed class NotificationActionEventArgs(int id, string actionId, string? text, IReadOnlyDictionary<string, string> data) : EventArgs
{
    /// <summary>The notification's Id.</summary>
    public int Id { get; } = id;

    /// <summary>The action's Id.</summary>
    public string ActionId { get; } = actionId;

    /// <summary>What the user typed, dictated or chose, for an action with a TextInput.</summary>
    public string? Text { get; } = text;

    /// <summary>The notification's Data, empty for a notification without any.</summary>
    public IReadOnlyDictionary<string, string> Data { get; } = data;
}
