using Android;
using Android.App;
using Android.Content;
using Android.Provider;
using Watchious.Essentials;

[assembly: UsesPermission(Manifest.Permission.PostNotifications)]

namespace Watchious.Hosts.WearOS.Essentials;

// A scheduled notification waits as an alarm (WearOSNotificationAlarms). WearOSNotificationContent shows it.
internal sealed class WearOSLocalNotifications(
    Context context,
    WearOSPermissions permissions,
    NotificationResponses responses,
    NotificationOptions options) : ILocalNotifications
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
        options.ThrowIfUnknown(notification);
        notification = NotificationRepeats.Start(notification, DateTimeOffset.UtcNow, TimeZoneInfo.Local);
        var isAllowed = await RequestPermissionAsync();
        if (!isAllowed)
        {
            throw new PermissionException("The user didn't allow notifications.");
        }

        if (notification.NotifyTime is null || notification.NotifyTime <= DateTimeOffset.UtcNow)
        {
            // It replaces a scheduled one with its id, which would otherwise still show up later.
            WearOSNotificationAlarms.Remove(notification.Id);
            WearOSNotificationContent.Post(context, notification);
            return;
        }

        WearOSNotificationAlarms.Add(notification);
    }

    public Task<IReadOnlyList<LocalNotification>> GetPendingAsync()
    {
        return Task.Run(WearOSNotificationAlarms.Schedule.GetAll);
    }

    public void Cancel(int id)
    {
        WearOSNotificationAlarms.Remove(id);
        WearOSNotificationContent.Cancel(context, id);
    }

    public void CancelAll()
    {
        WearOSNotificationAlarms.RemoveAll();
        NotificationManager.FromContext(context)?.CancelAll();
    }
}
