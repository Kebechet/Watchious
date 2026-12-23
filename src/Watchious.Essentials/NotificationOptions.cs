namespace Watchious.Essentials;

// The app's notification settings, from builder.ConfigureNotifications. They belong to the builder because a scheduled
// notification can come, and an action can run, in a process that shows no page.
public sealed class NotificationOptions
{
    private readonly List<NotificationCategory> _categories = [];

    public IReadOnlyList<NotificationCategory> Categories => _categories;

    // The actions of each notification with this CategoryId.
    public NotificationOptions AddCategory(string id, params IReadOnlyList<NotificationAction> actions)
    {
        if (FindCategory(id) is not null)
        {
            throw new ArgumentException($"There is already a notification category '{id}'.", nameof(id));
        }

        _categories.Add(new NotificationCategory(id, actions));
        return this;
    }

    internal NotificationCategory? FindCategory(string? id)
    {
        return _categories.FirstOrDefault(category => category.Id == id);
    }

    internal void ThrowIfUnknown(string? categoryId)
    {
        if (categoryId is not null && FindCategory(categoryId) is null)
        {
            throw new ArgumentException($"There is no notification category '{categoryId}'. Add it with builder.ConfigureNotifications.");
        }
    }
}

public sealed record NotificationCategory(string Id, IReadOnlyList<NotificationAction> Actions);

// A button under the notification. INotificationHandler.OnActionAsync gets its Id. The notification goes away.
public sealed record NotificationAction(string Id, string Title)
{
    // Opens the app, on the notification's Route if it has one. Without it the action runs with the app closed.
    public bool OpensApp { get; init; }

    // Red on watchOS. Wear OS has no such style.
    public bool IsDestructive { get; init; }

    // Asks the user for a text, typed or dictated.
    public NotificationTextInput? TextInput { get; init; }
}

// Wear OS shows the suggested replies above its keyboard. watchOS offers its own.
public sealed record NotificationTextInput(string? Placeholder = null, params IReadOnlyList<string> SuggestedReplies);
