using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Watchious.Essentials;
using Watchious.Hosting;

namespace Watchious.Hosts.watchOS.Essentials;

internal sealed class WatchOSLocalNotifications(NotificationResponses responses, NotificationOptions options) : ILocalNotifications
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
        var result = await WatchOSCallbacks.RunAsync(WatchOSNative.NotificationsRequestPermission);
        return result == 1;
    }

    public Task<bool> RequestExactAlarmPermissionAsync()
    {
        return Task.FromResult(true);
    }

    public async Task ShowAsync(LocalNotification notification)
    {
        options.ThrowIfUnknown(notification.CategoryId);
        var isAllowed = await RequestPermissionAsync();
        if (!isAllowed)
        {
            throw new PermissionException("The user didn't allow notifications.");
        }

        var delay = notification.NotifyTime is null ? 0 : Math.Max(0, (notification.NotifyTime.Value - DateTimeOffset.UtcNow).TotalSeconds);
        var content = new WatchOSNotification(notification.Id, notification.Title, notification.Body, notification.Route, notification.Data, notification.CategoryId, delay);
        var json = JsonSerializer.Serialize(content, WatchOSNotificationsJsonContext.Default.WatchOSNotification);
        var result = await WatchOSCallbacks.RunAsync(token => WatchOSNative.NotificationsShow(json, token));
        if (result != 1)
        {
            throw new InvalidOperationException("watchOS didn't take the notification; the device log says why.");
        }
    }

    public void Cancel(int id)
    {
        WatchOSNative.NotificationsCancel(id);
    }

    public void CancelAll()
    {
        WatchOSNative.NotificationsCancelAll();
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
            WatchOSNative.NotificationsResponseHandled(token);
        }
    }
}

// As Notifications.swift reads it. A delay of 0 shows it now.
internal sealed record WatchOSNotification(
    int Id,
    string Title,
    string? Body,
    string? Route,
    IReadOnlyDictionary<string, string>? Data,
    string? CategoryId,
    double Delay);

// Source-generated, so it works under NativeAOT on the watch.
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(WatchOSNotification))]
[JsonSerializable(typeof(IReadOnlyList<NotificationCategory>))]
[JsonSerializable(typeof(NotificationResponse))]
internal sealed partial class WatchOSNotificationsJsonContext : JsonSerializerContext;
