using System.Text.Json;
using Watchious.Essentials;
using Watchious.Hosts.watchOS.Essentials;

namespace Watchious.Preview;

// The app's notifications on the watch that a live host runs on: LiveNotifications.kt, and on an Apple Watch the host's own
// Notifications.swift. The watch shows one at its time by itself, as the live host can be closed by then.
internal sealed class LiveNotifications(LiveWatch live, PreviewPlatform platform, NotificationOptions options, TimeProvider time)
{
    public const string Feature = "Notifications";

    public bool IsSupported => live.Has(Feature);

    // Those that wait take the place of all that the watch still had waiting: a test reminder from yesterday mustn't come today.
    public void Start(IReadOnlyList<LocalNotification> waiting)
    {
        live.Call("notifications.start", new
        {
            channels = options.Channels.Select(channel => new
            {
                id = channel.Id,
                name = channel.Name,
                description = channel.Description,
                isPassive = channel.Level == NotificationInterruptionLevel.Passive,
                isSilent = channel.IsSilent,
            }),
            categories = JsonSerializer.SerializeToElement(options.Categories, WatchOSNotificationsJsonContext.Default.IReadOnlyListNotificationCategory),
        });
        foreach (var notification in waiting)
        {
            _ = live.AskAsync("notifications.show", Describe(notification));
        }
    }

    // Now or at its time, in the place of an earlier one with its id.
    public async Task ShowAsync(LocalNotification notification)
    {
        // Apple's number.
        var answer = await live.AskAsync("notifications.show", Describe(notification));
        if (answer.GetInt32() != 1)
        {
            throw new InvalidOperationException("The watch didn't take the notification; its log says why.");
        }
    }

    public void Cancel(int id)
    {
        live.Call("notifications.cancel", new { id });
    }

    public void CancelAll()
    {
        live.Call("notifications.cancelAll");
    }

    // With the picture itself, whose file only this computer has.
    private object Describe(LocalNotification notification)
    {
        var picture = PreviewLocalNotifications.ReadPicture(notification.ImagePath);
        var now = time.GetUtcNow();
        if (platform == PreviewPlatform.watchOS)
        {
            var native = WatchOSNotification.Of(notification with { ImagePath = null }, options, now);
            return new
            {
                notification = JsonSerializer.SerializeToElement(native, WatchOSNotificationsJsonContext.Default.WatchOSNotification),
                picture,
                // watchOS tells by it what kind of picture it is.
                pictureExtension = Path.GetExtension(notification.ImagePath)?.TrimStart('.'),
            };
        }

        return new
        {
            id = notification.Id,
            title = notification.Title,
            subtitle = notification.Subtitle,
            body = notification.Body,
            picture,
            messages = notification.Messages?.Select(message => new { sender = message.Sender, text = message.Text, time = message.Time.ToUnixTimeMilliseconds() }),
            group = notification.Group,
            channel = options.FindChannel(notification.ChannelId)?.Id,
            route = notification.Route,
            data = notification.Data,
            dismissalId = notification.DismissalId,
            actions = (options.FindCategory(notification.CategoryId)?.Actions ?? []).Select(action => new
            {
                id = action.Id,
                title = action.Title,
                opensApp = action.OpensApp,
                // Null for one that asks for no text.
                placeholder = action.TextInput is null ? null : action.TextInput.Placeholder ?? action.Title,
                replies = action.TextInput?.SuggestedReplies ?? [],
            }),
            delay = notification.NotifyTime is null ? 0 : (long)(notification.NotifyTime.Value - now).TotalMilliseconds,
            repeat = notification.Repeat.ToString(),
            interval = (long)(notification.RepeatInterval ?? TimeSpan.Zero).TotalMilliseconds,
        };
    }
}
