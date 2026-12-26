using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Preview;

// Gone with this process, unlike on a watch: a test reminder from yesterday mustn't come today.
internal sealed class PreviewNotificationList : IListStore<LocalNotification>
{
    private List<LocalNotification> _notifications = [];

    public List<LocalNotification> Load()
    {
        return _notifications;
    }

    public void Save(List<LocalNotification> items)
    {
        _notifications = items;
    }
}

// Shows notifications on the page, over the watch or beside a live host's.
internal sealed class PreviewLocalNotifications : ILocalNotifications, IDisposable
{
    // A timer can't wait much longer than a month.
    private static readonly TimeSpan LongestWait = TimeSpan.FromDays(1);

    private readonly PreviewWatch _watch;
    private readonly IPermissions _permissions;
    private readonly NotificationResponses _responses;
    private readonly NotificationOptions _options;
    private readonly ILogger _logger;
    private readonly TimeProvider _time;
    private readonly ITimer _timer;
    private readonly ConcurrentDictionary<int, LocalNotification> _shown = new();

    public PreviewLocalNotifications(
        PreviewWatch watch,
        IPermissions permissions,
        NotificationResponses responses,
        NotificationOptions options,
        ILogger logger,
        TimeProvider time)
    {
        _watch = watch;
        _permissions = permissions;
        _responses = responses;
        _options = options;
        _logger = logger;
        _time = time;
        _timer = time.CreateTimer(_ => ShowDue(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        WaitForNext();
    }

    public event EventHandler<NotificationTappedEventArgs>? NotificationTapped
    {
        add => _responses.Tapped += value;
        remove => _responses.Tapped -= value;
    }

    public event EventHandler<NotificationActionEventArgs>? ActionInvoked
    {
        add => _responses.ActionInvoked += value;
        remove => _responses.ActionInvoked -= value;
    }

    public bool IsSupported => true;

    public IReadOnlyCollection<LocalNotification> Shown => [.. _shown.Values];

    public bool CanScheduleExactAlarms => true;

    private NotificationSchedule Schedule => _watch.NotificationSchedule;

    public async Task<bool> RequestPermissionAsync()
    {
        var status = await _permissions.RequestAsync<Permissions.PostNotifications>();
        return status is PermissionStatus.Granted or PermissionStatus.Limited;
    }

    public Task<bool> RequestExactAlarmPermissionAsync()
    {
        return Task.FromResult(CanScheduleExactAlarms);
    }

    public async Task ShowAsync(LocalNotification notification)
    {
        _options.ThrowIfUnknown(notification);
        notification = NotificationRepeats.Start(notification, _time.GetUtcNow(), _time.LocalTimeZone);
        var isAllowed = await RequestPermissionAsync();
        if (!isAllowed)
        {
            throw new PermissionException("The user didn't allow notifications.");
        }

        if (notification.NotifyTime is null || notification.NotifyTime <= _time.GetUtcNow())
        {
            Schedule.Take(notification.Id);
            Show(notification);
            return;
        }

        Schedule.Add(notification);
        WaitForNext();
    }

    public Task<IReadOnlyList<LocalNotification>> GetPendingAsync()
    {
        return Task.FromResult(Schedule.GetAll());
    }

    public void Cancel(int id)
    {
        Schedule.Take(id);
        TakeShown(id);
    }

    public void CancelAll()
    {
        Schedule.TakeAll();
        foreach (var id in _shown.Keys)
        {
            TakeShown(id);
        }
    }

    // The shown ones again, for a page that was opened after they came.
    public void ShowAgain()
    {
        foreach (var notification in _shown.Values)
        {
            _watch.SendToPage(ToMessage(notification));
        }
    }

    // What the user did with one on the page. Returns the page of the app to open, if any.
    public string? Answer(PreviewNotificationAnswer answer)
    {
        var notification = TakeShown(answer.Id);
        if (notification is null || answer.IsDismissed)
        {
            return null;
        }

        // On a thread of its own, as INotificationHandler promises.
        _ = Task.Run(() => _responses.HandleAsync(new NotificationResponse(answer.Id, answer.ActionId, answer.Text, notification.Data)));
        var opensApp = answer.ActionId is null || FindActions(notification).Any(action => action.Id == answer.ActionId && action.OpensApp);
        return opensApp ? notification.Route : null;
    }

    public void Dispose()
    {
        _timer.Dispose();
    }

    private void ShowDue()
    {
        var now = _time.GetUtcNow();
        foreach (var due in Schedule.GetAll().Where(notification => notification.NotifyTime <= now))
        {
            // Null when another page of the preview has shown it meanwhile.
            var notification = Schedule.TakeDue(due.Id, now, _time.LocalTimeZone);
            if (notification is not null)
            {
                Show(notification);
            }
        }

        WaitForNext();
    }

    private void WaitForNext()
    {
        var next = Schedule.GetAll().Min(notification => notification.NotifyTime);
        if (next is null)
        {
            _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            return;
        }

        var wait = next.Value - _time.GetUtcNow();
        _timer.Change(wait < TimeSpan.Zero ? TimeSpan.Zero : wait > LongestWait ? LongestWait : wait, Timeout.InfiniteTimeSpan);
    }

    private void Show(LocalNotification notification)
    {
        _shown[notification.Id] = notification;
        _logger.LogInformation("Notification \"{Title}\": {Body}", notification.Title, notification.Body);
        _watch.SendToPage(ToMessage(notification));
    }

    private LocalNotification? TakeShown(int id)
    {
        if (!_shown.TryRemove(id, out var notification))
        {
            return null;
        }

        _watch.SendToPage(new { goneNotification = id });
        return notification;
    }

    private IReadOnlyList<NotificationAction> FindActions(LocalNotification notification)
    {
        return _options.FindCategory(notification.CategoryId)?.Actions ?? [];
    }

    private object ToMessage(LocalNotification notification)
    {
        // Only Wear OS shows a chat.
        var messages = _watch.Platform == PreviewPlatform.WearOS ? notification.Messages : null;
        return new
        {
            notification = new
            {
                id = notification.Id,
                title = notification.Title,
                subtitle = notification.Subtitle,
                body = messages is null ? notification.Body : string.Join('\n', messages.Select(message => $"{message.Sender}: {message.Text}")),
                image = ReadImage(notification.ImagePath),
                actions = FindActions(notification).Select(action => new
                {
                    id = action.Id,
                    title = action.Title,
                    opensApp = action.OpensApp,
                    isDestructive = action.IsDestructive && _watch.Platform == PreviewPlatform.watchOS,
                    placeholder = action.TextInput is null ? null : action.TextInput.Placeholder ?? "",
                    replies = action.TextInput?.SuggestedReplies ?? [],
                }),
            },
        };
    }

    // The page can't read the computer's files. Null for a picture that can't be read, which a watch leaves out too.
    private static string? ReadImage(string? path)
    {
        try
        {
            return path is null ? null : $"data:;base64,{Convert.ToBase64String(File.ReadAllBytes(path))}";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}
