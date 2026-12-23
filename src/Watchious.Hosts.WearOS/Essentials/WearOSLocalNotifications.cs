using Android;
using Android.App;
using Android.Content;
using Watchious.Essentials;

[assembly: UsesPermission(Manifest.Permission.PostNotifications)]

namespace Watchious.Hosts.WearOS.Essentials;

// Notifications on the app's own channel; a scheduled one is posted by WatchiousNotificationReceiver when its alarm
// fires. An exact alarm needs the user's consent from Android 14 (the app may declare SCHEDULE_EXACT_ALARM); without it
// the alarm is inexact and Android may deliver it a little late.
internal sealed class WearOSLocalNotifications(Context context, WearOSPermissions permissions) : ILocalNotifications
{
    private const string ScheduledFile = "watchious_notifications";
    private const string ScheduledIds = "scheduled_ids";

    // The app and WatchiousNotificationReceiver both change the scheduled ids.
    private static readonly Lock ScheduledLock = new();

    public bool IsSupported => true;

    // Before Android 13 there is nothing to ask for, but the user can still have turned the app's notifications off.
    public Task<bool> RequestPermissionAsync()
    {
        return OperatingSystem.IsAndroidVersionAtLeast(33)
            ? permissions.RequestAnyAsync(Manifest.Permission.PostNotifications)
            : Task.FromResult(NotificationManager.FromContext(context)?.AreNotificationsEnabled() ?? false);
    }

    public async Task ShowAsync(LocalNotification notification)
    {
        var isAllowed = await RequestPermissionAsync();
        if (!isAllowed)
        {
            throw new PermissionException("The user didn't allow notifications.");
        }

        if (notification.NotifyTime is null || notification.NotifyTime <= DateTimeOffset.UtcNow)
        {
            // It replaces a scheduled one with its id, which would otherwise still show up later.
            CancelAlarm(notification.Id);
            UpdateScheduled(ids => ids.Remove(notification.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            WatchiousNotificationReceiver.Post(context, notification);
            return;
        }

        var alarms = (AlarmManager)context.GetSystemService(Context.AlarmService)!;
        var trigger = notification.NotifyTime.Value.ToUnixTimeMilliseconds();
        var pending = WatchiousNotificationReceiver.CreateAlarmIntent(context, notification);
        if (!OperatingSystem.IsAndroidVersionAtLeast(31) || alarms.CanScheduleExactAlarms())
        {
            alarms.SetExactAndAllowWhileIdle(AlarmType.RtcWakeup, trigger, pending);
        }
        else
        {
            alarms.SetAndAllowWhileIdle(AlarmType.RtcWakeup, trigger, pending);
        }

        UpdateScheduled(ids => ids.Add(notification.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    public void Cancel(int id)
    {
        CancelAlarm(id);
        UpdateScheduled(ids => ids.Remove(id.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        NotificationManager.FromContext(context)?.Cancel(id);
    }

    public void CancelAll()
    {
        UpdateScheduled(ids =>
        {
            foreach (var id in ids)
            {
                if (int.TryParse(id, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var notificationId))
                {
                    CancelAlarm(notificationId);
                }
            }

            ids.Clear();
        });
        NotificationManager.FromContext(context)?.CancelAll();
    }

    internal static void UpdateScheduled(Context context, Action<HashSet<string>> update)
    {
        lock (ScheduledLock)
        {
            var preferences = context.GetSharedPreferences(ScheduledFile, FileCreationMode.Private)!;
            HashSet<string> ids = [.. preferences.GetStringSet(ScheduledIds, null) ?? []];
            update(ids);
            using var editor = preferences.Edit()!;
            editor.PutStringSet(ScheduledIds, ids)!.Apply();
        }
    }

    private void CancelAlarm(int id)
    {
        var alarms = (AlarmManager)context.GetSystemService(Context.AlarmService)!;
        var pending = WatchiousNotificationReceiver.FindAlarmIntent(context, id);
        if (pending is not null)
        {
            alarms.Cancel(pending);
            pending.Cancel();
        }
    }

    private void UpdateScheduled(Action<HashSet<string>> update)
    {
        UpdateScheduled(context, update);
    }
}

// Posts a scheduled notification when its alarm fires, also when the app isn't running.
[BroadcastReceiver(Exported = false)]
internal sealed class WatchiousNotificationReceiver : BroadcastReceiver
{
    private const string ChannelId = "watchious_notifications";
    private const string ExtraId = "watchious_notification_id";
    private const string ExtraTitle = "watchious_notification_title";
    private const string ExtraBody = "watchious_notification_body";
    private const string ExtraRoute = "watchious_notification_route";

    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is null || intent is null)
        {
            return;
        }

        var id = intent.GetIntExtra(ExtraId, 0);
        Post(context, new LocalNotification(id, intent.GetStringExtra(ExtraTitle) ?? "", intent.GetStringExtra(ExtraBody))
        {
            Route = intent.GetStringExtra(ExtraRoute),
        });
        WearOSLocalNotifications.UpdateScheduled(context, ids => ids.Remove(id.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    public static void Post(Context context, LocalNotification notification)
    {
        var manager = NotificationManager.FromContext(context)!;
        if (manager.GetNotificationChannel(ChannelId) is null)
        {
            using var channel = new NotificationChannel(ChannelId, "Notifications", NotificationImportance.High);
            manager.CreateNotificationChannel(channel);
        }

        // Android refuses a notification without an icon; an app without one of its own gets a system icon.
        var icon = context.ApplicationInfo!.Icon != 0 ? context.ApplicationInfo.Icon : Android.Resource.Drawable.IcDialogInfo;
        using var launch = context.PackageManager!.GetLaunchIntentForPackage(context.PackageName!)!;
        // PendingIntents that differ only in their extras are the same one to Android, so without its own identifier this one
        // would take over the route of a workout's (WatchiousWorkoutService), and the other way round.
        launch.SetIdentifier("watchious_notification");
        launch.PutExtra(WatchiousActivity.RouteExtra, notification.Route);
        var open = PendingIntent.GetActivity(context, notification.Id, launch, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);
        using var builder = new Notification.Builder(context, ChannelId)
            .SetSmallIcon(icon)!
            .SetContentTitle(notification.Title)!
            .SetContentText(notification.Body)!
            .SetContentIntent(open)!
            .SetAutoCancel(true)!;
        manager.Notify(notification.Id, builder.Build());
    }

    public static PendingIntent CreateAlarmIntent(Context context, LocalNotification notification)
    {
        using var intent = new Intent(context, typeof(WatchiousNotificationReceiver));
        intent.PutExtra(ExtraId, notification.Id);
        intent.PutExtra(ExtraTitle, notification.Title);
        intent.PutExtra(ExtraBody, notification.Body);
        intent.PutExtra(ExtraRoute, notification.Route);
        return PendingIntent.GetBroadcast(context, notification.Id, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }

    public static PendingIntent? FindAlarmIntent(Context context, int id)
    {
        using var intent = new Intent(context, typeof(WatchiousNotificationReceiver));
        return PendingIntent.GetBroadcast(context, id, intent, PendingIntentFlags.Immutable | PendingIntentFlags.NoCreate);
    }
}
