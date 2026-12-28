using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Watchious.Essentials;
using Watchious.Hosting;

namespace Watchious.Hosts.watchOS.Essentials;

internal sealed class WatchOSLocalNotifications(IPermissions permissions, NotificationResponses responses, NotificationOptions options) : ILocalNotifications
{
    public event EventHandler<NotificationTappedEventArgs>? NotificationTapped
    {
        add => responses.Tapped += value;
        remove => responses.Tapped -= value;
    }

    public event EventHandler<NotificationActionEventArgs>? ActionInvoked
    {
        add => responses.ActionInvoked += value;
        remove => responses.ActionInvoked -= value;
    }

    public bool IsSupported => true;

    public bool CanScheduleExactAlarms => true;

    public async Task<bool> RequestPermissionAsync()
    {
        var status = await permissions.RequestAsync<Permissions.PostNotifications>();
        return status is PermissionStatus.Granted or PermissionStatus.Limited;
    }

    public Task<bool> RequestExactAlarmPermissionAsync()
    {
        return Task.FromResult(true);
    }

    public async Task ShowAsync(LocalNotification notification)
    {
        options.ThrowIfUnknown(notification);
        var now = DateTimeOffset.UtcNow;
        notification = NotificationRepeats.Start(notification, now, TimeZoneInfo.Local);
        var isAllowed = await RequestPermissionAsync();
        if (!isAllowed)
        {
            throw new PermissionException("The user didn't allow notifications.");
        }

        var json = JsonSerializer.Serialize(WatchOSNotification.Of(notification, options, DateTimeOffset.UtcNow), WatchOSNotificationsJsonContext.Default.WatchOSNotification);
        var result = await WatchOSCallbacks.RunAsync(token => WatchOSNative.NotificationsShow(json, token));
        if (result != 1)
        {
            throw new InvalidOperationException("watchOS didn't take the notification; the device log says why.");
        }
    }

    public Task<IReadOnlyList<LocalNotification>> GetPendingAsync()
    {
        return Task.Run(ReadPending);
    }

    public void Cancel(int id)
    {
        WatchOSNative.NotificationsCancel(id);
    }

    public void CancelAll()
    {
        WatchOSNative.NotificationsCancelAll();
    }

    private static IReadOnlyList<LocalNotification> ReadPending()
    {
        var json = WatchOSNative.TakeString(WatchOSNative.NotificationsPending()) ?? "[]";
        var now = DateTimeOffset.UtcNow;
        return
        [
            .. JsonSerializer.Deserialize(json, NotificationScheduleJsonContext.Default.ListLocalNotification)!.Select(notification =>
                notification.Repeat == NotificationRepeat.None
                    ? notification
                    : notification with { NotifyTime = NotificationRepeats.FindNext(notification, now, TimeZoneInfo.Local) }),
        ];
    }
}

// The app's side of the host's notification delegate.
internal static class WatchOSNotificationCenter
{
    private static WatchiousApp? _app;

    // watchOS forgets an app's categories when the app ends.
    public static void Start(WatchiousApp app)
    {
        _app = app;
        var categories = app.Services.GetRequiredService<NotificationOptions>().Categories;
        if (categories.Count > 0)
        {
            WatchOSNative.NotificationsSetCategories(JsonSerializer.Serialize(categories, WatchOSNotificationsJsonContext.Default.IReadOnlyListNotificationCategory));
        }

        var views = app.Services.GetRequiredService<NotificationViews>().Settings;
        if (views.Count > 0)
        {
            WatchOSNative.NotificationsSetViews(JsonSerializer.Serialize(views, WatchOSNotificationsJsonContext.Default.IReadOnlyListNotificationViewSettings));
        }
    }

    // The watch shows a notification that the app draws itself, or no longer: then without the JSON.
    public static void ShowView(long id, string? json)
    {
        var views = _app?.Services.GetRequiredService<NotificationViews>();
        var content = json is null ? null : JsonSerializer.Deserialize(json, WatchOSNotificationsJsonContext.Default.NotificationContent);
        if (content is null)
        {
            views?.Remove(id);
        }
        else
        {
            views?.Show(id, content);
        }
    }

    // watchOS may suspend the app once the host knows that the response is handled, so that comes last, whatever happens.
    public static async Task HandleResponseAsync(long token, string json)
    {
        try
        {
            var response = JsonSerializer.Deserialize(json, WatchOSNotificationsJsonContext.Default.NotificationResponse);
            if (_app is not null && response is not null)
            {
                await _app.StartServicesAsync();
                await _app.Services.GetRequiredService<NotificationResponses>().HandleAsync(response);
            }
        }
        catch (Exception exception)
        {
            _app?.ReportError(exception);
        }
        finally
        {
            WatchOSNative.WorkDone(token);
        }
    }
}
