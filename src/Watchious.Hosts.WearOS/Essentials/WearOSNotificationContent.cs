using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Media;
using Watchious.Essentials;
using AndroidChannel = Android.App.NotificationChannel;

namespace Watchious.Hosts.WearOS.Essentials;

// Shows a notification: on its channel, in its group, with its picture or chat.
internal static class WearOSNotificationContent
{
    private const string DefaultChannelId = "watchious_notifications";
    private const string GroupSummaryTag = "watchious_group:";
    private const int LongestPictureSide = 1024;

    // As the process starts, so that the user finds every kind of notification in the settings before the first one comes.
    // Creating a channel again updates only its name and description.
    public static void CreateChannels(Context context, NotificationOptions options)
    {
        var manager = NotificationManager.FromContext(context)!;
        foreach (var channel in options.Channels)
        {
            var importance = channel.Level == NotificationInterruptionLevel.Passive ? NotificationImportance.Low : NotificationImportance.High;
            using var androidChannel = new AndroidChannel(channel.Id, channel.Name, importance);
            androidChannel.Description = channel.Description;
            androidChannel.EnableVibration(!channel.IsSilent);
            if (channel.IsSilent)
            {
                androidChannel.SetSound(null, null);
            }
            else if (channel.Sound is not null)
            {
                using var attributes = new AudioAttributes.Builder()
                    .SetUsage(AudioUsageKind.Notification)!
                    .SetContentType(AudioContentType.Sonification)!
                    .Build();
                androidChannel.SetSound(GetSound(context, channel), attributes);
            }

            manager.CreateNotificationChannel(androidChannel);
        }

        using var defaultChannel = manager.GetNotificationChannel(DefaultChannelId);
        if (defaultChannel is not null)
        {
            CreateDefaultChannel(context);
        }
    }

    // By its name: Android keeps the address of the channel's sound, and a resource's number can change with an update of the app.
    private static Android.Net.Uri GetSound(Context context, Watchious.Essentials.NotificationChannel channel)
    {
        if (context.Resources!.GetIdentifier(channel.Sound, "raw", context.PackageName) == 0)
        {
            throw new InvalidOperationException($"The app has no sound '{channel.Sound}' for its notification channel '{channel.Id}'. Its project needs <WatchiousNotificationSound Include=\"Resources/Sounds/{channel.Sound}.wav\" />.");
        }

        return Android.Net.Uri.Parse($"{ContentResolver.SchemeAndroidResource}://{context.PackageName}/raw/{channel.Sound}")!;
    }

    public static void Post(Context context, LocalNotification notification)
    {
        // One scheduled by an older version of the app may name a channel or a category that is gone.
        var options = WatchiousProcess.NotificationOptions;
        var channelId = options?.FindChannel(notification.ChannelId)?.Id ?? CreateDefaultChannel(context);
        var category = options?.FindCategory(notification.CategoryId);

        using var builder = CreateBuilder(context, channelId, notification.Group)
            .SetContentTitle(notification.Title)!
            .SetContentText(notification.Body)!
            .SetSubText(notification.Subtitle)!
            .SetStyle(CreateStyle(notification))!
            .SetContentIntent(WearOSNotificationIntents.CreateTap(context, notification))!
            .SetAutoCancel(true)!;
        foreach (var action in category?.Actions ?? [])
        {
            builder.AddAction(WearOSNotificationIntents.CreateAction(context, notification, action));
        }

        if (notification.DismissalId is not null)
        {
            using var extender = new Notification.WearableExtender();
            builder.Extend(extender.SetDismissalId(notification.DismissalId)!);
        }

        var manager = NotificationManager.FromContext(context)!;
        manager.Notify(notification.Id, builder.Build());
        if (notification.Group is not null && HasOthers(manager, notification.Group, notification.Id))
        {
            using var summary = CreateBuilder(context, channelId, notification.Group)
                .SetGroupSummary(true)!
                .SetGroupAlertBehavior(NotificationGroupAlertBehavior.Children)!;
            manager.Notify(GroupSummaryTag + notification.Group, 0, summary.Build());
        }
    }

    // Android stacks a group only under a summary, which it doesn't take away with the group's last notification.
    public static void Cancel(Context context, int id)
    {
        var manager = NotificationManager.FromContext(context)!;
        manager.Cancel(id);
        foreach (var summary in (manager.GetActiveNotifications() ?? []).Where(active => active.Tag?.StartsWith(GroupSummaryTag, StringComparison.Ordinal) == true))
        {
            var group = summary.Notification?.Group;
            if (group is not null && !HasOthers(manager, group, id))
            {
                manager.Cancel(summary.Tag, summary.Id);
            }
        }
    }

    // Just after a cancel, Android still lists the notification.
    private static bool HasOthers(NotificationManager manager, string group, int id)
    {
        return (manager.GetActiveNotifications() ?? []).Any(active => active.Tag is null && active.Id != id && active.Notification?.Group == group);
    }

    private static Notification.Builder CreateBuilder(Context context, string channelId, string? group)
    {
        return new Notification.Builder(context, channelId).SetSmallIcon(WearOSSmallIcon.Get(context))!.SetGroup(group)!;
    }

    private static string CreateDefaultChannel(Context context)
    {
        using var channel = new AndroidChannel(DefaultChannelId, WatchiousProcess.Texts.Notifications, NotificationImportance.High);
        channel.EnableVibration(true);
        NotificationManager.FromContext(context)!.CreateNotificationChannel(channel);
        return DefaultChannelId;
    }

    private static Notification.Style CreateStyle(LocalNotification notification)
    {
        if (notification.Messages is not null && notification.Messages.Count > 0)
        {
            return CreateChat(notification, notification.Messages);
        }

        var picture = LoadPicture(notification.ImagePath);
        return picture is null
            ? new Notification.BigTextStyle().BigText(notification.Body)!
            : new Notification.BigPictureStyle().BigPicture(picture)!.SetSummaryText(notification.Body)!;
    }

    private static Notification.MessagingStyle CreateChat(LocalNotification notification, IReadOnlyList<NotificationMessage> messages)
    {
        // Stands for the user, whose own messages Android would show under this name.
        using var user = new Person.Builder().SetName("Me")!.Build();
        var chat = new Notification.MessagingStyle(user!);
        foreach (var message in messages)
        {
            using var sender = new Person.Builder().SetName(message.Sender)!.Build();
            chat.AddMessage(new Notification.MessagingStyle.Message(message.Text, message.Time.ToUnixTimeMilliseconds(), sender));
        }

        var isGroupChat = messages.DistinctBy(message => message.Sender).Count() > 1;
        if (isGroupChat)
        {
            chat.SetConversationTitle(notification.Title);
            chat.SetGroupConversation(true);
        }

        return chat;
    }

    // Android refuses a notification whose picture is too big for a transaction, so a photo is read at a fraction of its size.
    private static Bitmap? LoadPicture(string? path)
    {
        if (path is null)
        {
            return null;
        }

        using var size = new BitmapFactory.Options { InJustDecodeBounds = true };
        BitmapFactory.DecodeFile(path, size);
        using var options = new BitmapFactory.Options();
        options.InSampleSize = Math.Max(1, Math.Max(size.OutWidth, size.OutHeight) / LongestPictureSide);
        return BitmapFactory.DecodeFile(path, options);
    }
}
