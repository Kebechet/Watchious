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
        var withCriticalAlerts = options.Channels.Any(channel => channel.Level == NotificationInterruptionLevel.Critical) ? 1 : 0;
        var result = await WatchOSCallbacks.RunAsync(token => WatchOSNative.NotificationsRequestPermission(withCriticalAlerts, token));
        return result == 1;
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

        var json = JsonSerializer.Serialize(ToNative(notification), WatchOSNotificationsJsonContext.Default.WatchOSNotification);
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

    private WatchOSNotification ToNative(LocalNotification notification)
    {
        var channel = options.FindChannel(notification.ChannelId);
        var time = notification.NotifyTime?.DateTime;
        var isAtTimeOfDay = notification.Repeat is NotificationRepeat.Daily or NotificationRepeat.Weekly;
        var delay = notification.NotifyTime is null ? 0 : Math.Max(0, (notification.NotifyTime.Value - DateTimeOffset.UtcNow).TotalSeconds);
        return new WatchOSNotification(notification.Id, notification.Title, notification.Subtitle, notification.Body)
        {
            Route = notification.Route,
            Data = notification.Data,
            CategoryId = notification.CategoryId,
            Group = notification.Group,
            ImagePath = notification.ImagePath,
            Level = channel?.Level ?? NotificationInterruptionLevel.Active,
            IsSilent = channel?.IsSilent ?? false,
            Delay = delay,
            Interval = notification.Repeat == NotificationRepeat.Interval ? notification.RepeatInterval?.TotalSeconds : null,
            // Foundation counts the days of the week from 1, Sunday.
            Weekday = notification.Repeat == NotificationRepeat.Weekly ? (int)time!.Value.DayOfWeek + 1 : null,
            Hour = isAtTimeOfDay ? time?.Hour : null,
            Minute = isAtTimeOfDay ? time?.Minute : null,
            Second = isAtTimeOfDay ? time?.Second : null,
            Source = JsonSerializer.Serialize(notification, NotificationScheduleJsonContext.Default.LocalNotification),
        };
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

// As Notifications.swift reads it. It comes every Interval, or daily (weekly with a Weekday) at the Hour, Minute and Second, or
// once after the Delay, now with a Delay of 0.
internal sealed record WatchOSNotification(int Id, string Title, string? Subtitle, string? Body)
{
    public string? Route { get; init; }

    public IReadOnlyDictionary<string, string>? Data { get; init; }

    public string? CategoryId { get; init; }

    public string? Group { get; init; }

    public string? ImagePath { get; init; }

    public NotificationInterruptionLevel Level { get; init; }

    public bool IsSilent { get; init; }

    public double Delay { get; init; }

    public double? Interval { get; init; }

    public int? Weekday { get; init; }

    public int? Hour { get; init; }

    public int? Minute { get; init; }

    public int? Second { get; init; }

    // The LocalNotification, for GetPendingAsync.
    public required string Source { get; init; }
}

// Source-generated, so it works under NativeAOT on the watch.
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(WatchOSNotification))]
[JsonSerializable(typeof(IReadOnlyList<NotificationCategory>))]
[JsonSerializable(typeof(NotificationResponse))]
internal sealed partial class WatchOSNotificationsJsonContext : JsonSerializerContext;
