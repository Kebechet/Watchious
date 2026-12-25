namespace Watchious.Essentials;

// The app's notification settings, from builder.ConfigureNotifications. They belong to the builder because a scheduled
// notification can come, and an action can run, in a process that shows no page.
public sealed class NotificationOptions
{
    private readonly Action<NotificationOptions>? _configure;
    private List<NotificationCategory> _categories = [];
    private List<NotificationChannel> _channels = [];

    public NotificationOptions()
    {
    }

    internal NotificationOptions(Action<NotificationOptions> configure)
    {
        _configure = configure;
        configure(this);
    }

    public IReadOnlyList<NotificationCategory> Categories => _categories;

    public IReadOnlyList<NotificationChannel> Channels => _channels;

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

    // The kind of each notification with this ChannelId.
    public NotificationOptions AddChannel(NotificationChannel channel)
    {
        if (FindChannel(channel.Id) is not null)
        {
            throw new ArgumentException($"There is already a notification channel '{channel.Id}'.", nameof(channel));
        }

        if (channel.IsSilent && channel.Sound is not null)
        {
            throw new ArgumentException($"The notification channel '{channel.Id}' is silent, so it can't have a sound.", nameof(channel));
        }

        _channels.Add(channel);
        return this;
    }

    // The same with the texts of the watch's new language: Wear OS lets the app run on when the user changes it.
    internal void Reload()
    {
        if (_configure is null)
        {
            return;
        }

        var reloaded = new NotificationOptions(_configure);
        _categories = reloaded._categories;
        _channels = reloaded._channels;
    }

    internal NotificationChannel? FindChannel(string? id)
    {
        return _channels.FirstOrDefault(channel => channel.Id == id);
    }

    internal NotificationCategory? FindCategory(string? id)
    {
        return _categories.FirstOrDefault(category => category.Id == id);
    }

    internal void ThrowIfUnknown(LocalNotification notification)
    {
        if (notification.CategoryId is not null && FindCategory(notification.CategoryId) is null)
        {
            throw new ArgumentException($"There is no notification category '{notification.CategoryId}'. Add it with builder.ConfigureNotifications.");
        }

        if (notification.ChannelId is not null && FindChannel(notification.ChannelId) is null)
        {
            throw new ArgumentException($"There is no notification channel '{notification.ChannelId}'. Add it with builder.ConfigureNotifications.");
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
