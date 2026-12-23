using Android;
using Android.App;
using Android.Content;
using Android.Provider;
using Watchious.Essentials;

[assembly: UsesPermission(Manifest.Permission.PostNotifications)]

namespace Watchious.Hosts.WearOS.Essentials;

// Notifications on the app's own channel. A scheduled one waits as an alarm (WearOSNotificationAlarms).
internal sealed class WearOSLocalNotifications(Context context, WearOSPermissions permissions) : ILocalNotifications
{
    private const string ChannelId = "watchious_notifications";

    public bool IsSupported => true;

    public bool CanScheduleExactAlarms => WearOSNotificationAlarms.CanBeExact;

    // Before Android 13 there is nothing to ask for, but the user can still have turned the app's notifications off.
    public Task<bool> RequestPermissionAsync()
    {
        return OperatingSystem.IsAndroidVersionAtLeast(33)
            ? permissions.RequestAnyAsync(Manifest.Permission.PostNotifications)
            : Task.FromResult(NotificationManager.FromContext(context)?.AreNotificationsEnabled() ?? false);
    }

    // Only Android 12 and later can lack it. An app that doesn't declare the permission has nothing to allow in Settings.
    public async Task<bool> RequestExactAlarmPermissionAsync()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(31) && !CanScheduleExactAlarms && WearOSPermissions.IsDeclared(Manifest.Permission.ScheduleExactAlarm))
        {
            using var settings = new Intent(Settings.ActionRequestScheduleExactAlarm, Android.Net.Uri.Parse("package:" + context.PackageName));
            await permissions.OpenSettingsAsync(settings);
        }

        return CanScheduleExactAlarms;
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
            WearOSNotificationAlarms.Remove(notification.Id);
            Post(context, notification);
            return;
        }

        WearOSNotificationAlarms.Add(notification);
    }

    public void Cancel(int id)
    {
        WearOSNotificationAlarms.Remove(id);
        NotificationManager.FromContext(context)?.Cancel(id);
    }

    public void CancelAll()
    {
        WearOSNotificationAlarms.RemoveAll();
        NotificationManager.FromContext(context)?.CancelAll();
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
}
