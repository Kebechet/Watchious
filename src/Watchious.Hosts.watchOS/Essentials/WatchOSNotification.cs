using System.Text.Json;
using System.Text.Json.Serialization;
using Watchious.Essentials;

namespace Watchious.Hosts.watchOS.Essentials;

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

    // One that repeats has been through NotificationRepeats.Start.
    public static WatchOSNotification Of(LocalNotification notification, NotificationOptions options, DateTimeOffset now)
    {
        var channel = options.FindChannel(notification.ChannelId);
        var time = notification.NotifyTime?.DateTime;
        var isAtTimeOfDay = notification.Repeat is NotificationRepeat.Daily or NotificationRepeat.Weekly;
        var delay = notification.NotifyTime is null ? 0 : Math.Max(0, (notification.NotifyTime.Value - now).TotalSeconds);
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

// Source-generated, so it works under NativeAOT on the watch.
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(WatchOSNotification))]
[JsonSerializable(typeof(IReadOnlyList<NotificationCategory>))]
[JsonSerializable(typeof(NotificationResponse))]
[JsonSerializable(typeof(IReadOnlyList<NotificationViewSettings>))]
[JsonSerializable(typeof(NotificationContent))]
internal sealed partial class WatchOSNotificationsJsonContext : JsonSerializerContext;
