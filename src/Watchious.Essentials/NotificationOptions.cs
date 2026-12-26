namespace Watchious.Essentials;

/// <summary>
/// The app's notification settings, from builder.ConfigureNotifications. They belong to the builder because a scheduled
/// notification can come, and an action can run, in a process that shows no page.
/// </summary>
public sealed class NotificationOptions
{
    private readonly Action<NotificationOptions>? _configure;
    private List<NotificationCategory> _categories = [];
    private List<NotificationChannel> _channels = [];

    /// <summary>Creates settings without any category or channel.</summary>
    public NotificationOptions()
    {
    }

    internal NotificationOptions(Action<NotificationOptions> configure)
    {
        _configure = configure;
        configure(this);
    }

    /// <summary>The categories, each with its actions.</summary>
    public IReadOnlyList<NotificationCategory> Categories => _categories;

    /// <summary>The kinds of notifications.</summary>
    public IReadOnlyList<NotificationChannel> Channels => _channels;

    /// <summary>Sets the actions of each notification with this CategoryId.</summary>
    /// <param name="id">The id for LocalNotification.CategoryId.</param>
    /// <param name="actions">The buttons under the notification.</param>
    /// <returns>The same settings.</returns>
    /// <exception cref="ArgumentException">There is one with this id.</exception>
    public NotificationOptions AddCategory(string id, params IReadOnlyList<NotificationAction> actions)
    {
        if (FindCategory(id) is not null)
        {
            throw new ArgumentException($"There is already a notification category '{id}'.", nameof(id));
        }

        _categories.Add(new NotificationCategory(id, actions));
        return this;
    }

    /// <summary>Adds the kind of each notification with this ChannelId.</summary>
    /// <param name="channel">The kind.</param>
    /// <returns>The same settings.</returns>
    /// <exception cref="ArgumentException">There is one with this Id, or it is silent and has a sound.</exception>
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

/// <summary>The actions of some notifications.</summary>
/// <param name="Id">The id for LocalNotification.CategoryId.</param>
/// <param name="Actions">The buttons under the notification.</param>
public sealed record NotificationCategory(string Id, IReadOnlyList<NotificationAction> Actions);

/// <summary>A button under the notification.</summary>
/// <remarks>INotificationHandler.OnActionAsync gets its Id. The notification goes away.</remarks>
/// <param name="Id">The id for the app's code.</param>
/// <param name="Title">The button's text.</param>
public sealed record NotificationAction(string Id, string Title)
{
    /// <summary>
    /// Whether it opens the app, on the notification's Route if it has one. Without it the action runs with the app closed.
    /// </summary>
    public bool OpensApp { get; init; }

    /// <summary>Whether it deletes something. Red on watchOS. Wear OS has no such style.</summary>
    public bool IsDestructive { get; init; }

    /// <summary>Asks the user for a text, typed or dictated.</summary>
    public NotificationTextInput? TextInput { get; init; }
}

/// <summary>How an action asks for a text.</summary>
/// <remarks>Wear OS shows the suggested replies above its keyboard. watchOS offers its own.</remarks>
/// <param name="Placeholder">The text in the empty field.</param>
/// <param name="SuggestedReplies">Answers to pick from.</param>
public sealed record NotificationTextInput(string? Placeholder = null, params IReadOnlyList<string> SuggestedReplies);
