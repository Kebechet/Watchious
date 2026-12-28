namespace Watchious.Essentials;

// The categories whose notifications the app draws itself, and the notifications that the watch shows with such a view now. A host
// adds and removes them, each under a number of its own, and the app's root draws them (NotificationsView).
internal sealed class NotificationViews(IReadOnlyList<NotificationViewSettings> settings)
{
    // As many as the Apple Watch host has scenes for (NotificationViews.swift).
    public const int MaximumCount = 12;

    private readonly Lock _lock = new();
    private List<ShownNotification> _shown = [];

    public event Action? Changed;

    public IReadOnlyList<NotificationViewSettings> Settings => settings;

    public IReadOnlyList<ShownNotification> Shown
    {
        get
        {
            lock (_lock)
            {
                return _shown;
            }
        }
    }

    // Does nothing for a notification without a view.
    public void Show(long id, NotificationContent content)
    {
        var view = Find(content.CategoryId);
        if (view is null)
        {
            return;
        }

        Change(shown => [.. shown.Where(notification => notification.Id != id), new ShownNotification(id, content, view.IsInteractive)]);
    }

    public void Remove(long id)
    {
        Change(shown => [.. shown.Where(notification => notification.Id != id)]);
    }

    public NotificationViewSettings? Find(string? categoryId)
    {
        return settings.FirstOrDefault(view => view.CategoryId == categoryId);
    }

    private void Change(Func<List<ShownNotification>, List<ShownNotification>> change)
    {
        lock (_lock)
        {
            _shown = change(_shown);
        }

        Changed?.Invoke();
    }
}

internal sealed record NotificationViewSettings(string CategoryId, bool IsInteractive);

internal sealed record ShownNotification(long Id, NotificationContent Content, bool IsInteractive);
