using Android.App;
using Android.Content;
using Android.OS;
using Watchious.Essentials;

[assembly: UsesPermission(Android.Manifest.Permission.ReceiveBootCompleted)]

namespace Watchious.Hosts.WearOS.Essentials;

// The alarms behind scheduled notifications. An alarm holds only the notification's id: the notification itself is in the
// schedule, from which RestoreAll sets the alarms again. Android drops an app's alarms when the watch restarts and when the
// app is force stopped.
internal static class WearOSNotificationAlarms
{
    private const string ExtraId = "watchious_notification_id";

    public static NotificationSchedule Schedule { get; } =
        new(Path.Combine(Application.Context.FilesDir!.AbsolutePath, "Watchious", "notifications.json"));

    public static bool CanBeExact => !OperatingSystem.IsAndroidVersionAtLeast(31) || Alarms.CanScheduleExactAlarms();

    private static AlarmManager Alarms => (AlarmManager)Application.Context.GetSystemService(Context.AlarmService)!;

    public static void Add(LocalNotification notification)
    {
        Schedule.Add(notification);
        SetAlarm(notification);
    }

    public static void Remove(int id)
    {
        if (Schedule.Take(id) is not null)
        {
            CancelAlarm(id);
        }
    }

    public static void RemoveAll()
    {
        foreach (var notification in Schedule.TakeAll())
        {
            CancelAlarm(notification.Id);
        }
    }

    // An alarm whose time has passed comes at once, and one that is still set is replaced by the same.
    public static void RestoreAll()
    {
        foreach (var notification in Schedule.GetAll())
        {
            SetAlarm(notification);
        }
    }

    public static void OnAlarm(Context context, Intent intent)
    {
        var id = intent.GetIntExtra(ExtraId, 0);
        var notification = Schedule.TakeDue(id, DateTimeOffset.UtcNow, TimeZoneInfo.Local);
        var next = Schedule.GetAll().FirstOrDefault(pending => pending.Id == id);
        if (next is not null)
        {
            SetAlarm(next);
        }

        if (notification is null)
        {
            return;
        }

        var watchStart = DateTimeOffset.UtcNow - TimeSpan.FromMilliseconds(SystemClock.ElapsedRealtime());
        var isMissed = notification.NotifyTime < watchStart;
        if (!isMissed || !notification.DropIfMissed)
        {
            WearOSNotificationContent.Post(context, notification);
        }
    }

    private static void SetAlarm(LocalNotification notification)
    {
        var time = notification.NotifyTime!.Value.ToUnixTimeMilliseconds();
        using var intent = new Intent(Application.Context, typeof(WatchiousNotificationReceiver));
        intent.PutExtra(ExtraId, notification.Id);
        var pending = PendingIntent.GetBroadcast(Application.Context, notification.Id, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
        if (CanBeExact)
        {
            Alarms.SetExactAndAllowWhileIdle(AlarmType.RtcWakeup, time, pending);
        }
        else
        {
            Alarms.SetAndAllowWhileIdle(AlarmType.RtcWakeup, time, pending);
        }
    }

    private static void CancelAlarm(int id)
    {
        using var intent = new Intent(Application.Context, typeof(WatchiousNotificationReceiver));
        var pending = PendingIntent.GetBroadcast(Application.Context, id, intent, PendingIntentFlags.Immutable | PendingIntentFlags.NoCreate);
        if (pending is not null)
        {
            Alarms.Cancel(pending);
            pending.Cancel();
        }
    }
}

// Shows a scheduled notification when its alarm comes, also when the app isn't running.
[BroadcastReceiver(Exported = false)]
internal sealed class WatchiousNotificationReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is not null && intent is not null)
        {
            WearOSNotificationAlarms.OnAlarm(context, intent);
        }
    }
}

// After the watch restarted (Android tells an app that the user has opened at least once), when the user allowed exact
// alarms, and when the watch is in another time zone.
[BroadcastReceiver(Exported = false)]
[IntentFilter([Intent.ActionBootCompleted, AlarmManager.ActionScheduleExactAlarmPermissionStateChanged, Intent.ActionTimezoneChanged])]
internal sealed class WatchiousNotificationRestoreReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (intent?.Action == Intent.ActionTimezoneChanged)
        {
            TimeZoneInfo.ClearCachedData();
            WearOSNotificationAlarms.Schedule.MoveRepeats(DateTimeOffset.UtcNow, TimeZoneInfo.Local);
        }

        WearOSNotificationAlarms.RestoreAll();
    }
}
