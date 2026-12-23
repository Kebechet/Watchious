using Android.App;
using Android.Content;
using AndroidX.Core.App;
using AndroidX.Wear.Ongoing;
using Watchious.Essentials;
using AndroidChannel = Android.App.NotificationChannel;

namespace Watchious.Hosts.WearOS.Essentials;

// What the watch shows of a session: an ongoing activity on the watch face while it runs, and the ringing alarm.
internal static class WearOSSessionNotifications
{
    // Next to the workout's (WatchiousWorkoutService).
    public const int OngoingId = 7302;

    private const int AlarmId = 7303;
    private const string SessionChannelId = "watchious_session";
    private const string AlarmChannelId = "watchious_alarm";

    public static Notification CreateOngoing(Context context, RuntimeSessionRequest? request)
    {
        CreateChannel(context, SessionChannelId, NotificationImportance.Low);
        var open = CreateOpenIntent(context, request);
        var builder = CreateBuilder(context, SessionChannelId, request, open);
        using var ongoing = new OngoingActivity.Builder(context, OngoingId, builder);
        ongoing.SetStaticIcon(GetIcon(context));
        ongoing.SetTouchIntent(open);
        if (request?.Text is not null)
        {
            using var status = new Status.Builder();
            status.AddTemplate(request.Text);
            ongoing.SetStatus(status.Build());
        }

        ongoing.Build()!.Apply(context);
        return builder.Build()!;
    }

    // Comes over what the user does. Android phones let an alarm open its app (setFullScreenIntent), but Wear OS doesn't:
    // https://developer.android.com/training/wearables/notifications/creating
    public static void ShowAlarm(Context context, RuntimeSessionRequest request)
    {
        CreateChannel(context, AlarmChannelId, NotificationImportance.High);
        var open = CreateOpenIntent(context, request);
        var stop = WatchiousSessionService.CreateStopIntent(context);
        var notification = CreateBuilder(context, AlarmChannelId, request, open)
            .SetCategory(NotificationCompat.CategoryAlarm)!
            .SetPriority(NotificationCompat.PriorityMax)!
            .AddAction(0, GetText(context, "watchious_alarm_stop"), stop)!
            .SetDeleteIntent(stop)!
            .Build();
        NotificationManager.FromContext(context)!.Notify(AlarmId, notification);
    }

    public static void CancelAlarm(Context context)
    {
        NotificationManager.FromContext(context)!.Cancel(AlarmId);
    }

    public static PendingIntent CreateOpenIntent(Context context, RuntimeSessionRequest? request)
    {
        using var intent = context.PackageManager!.GetLaunchIntentForPackage(context.PackageName!)!;
        intent.PutExtra(WatchiousActivity.RouteExtra, request?.Route);
        // Android takes PendingIntents that differ only in their extras for the same one.
        intent.SetIdentifier(SessionChannelId);
        return PendingIntent.GetActivity(context, 0, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }

    private static NotificationCompat.Builder CreateBuilder(Context context, string channelId, RuntimeSessionRequest? request, PendingIntent open)
    {
        return new NotificationCompat.Builder(context, channelId)
            .SetSmallIcon(GetIcon(context))!
            .SetContentTitle(context.ApplicationInfo!.LoadLabel(context.PackageManager!))!
            .SetContentText(request?.Text)!
            .SetContentIntent(open)!
            .SetVisibility(NotificationCompat.VisibilityPublic)!
            .SetOngoing(true)!;
    }

    // Its name is the string of the same name (platforms/WearOS/host/src/main/res/values/strings.xml).
    private static void CreateChannel(Context context, string id, NotificationImportance importance)
    {
        using var channel = new AndroidChannel(id, GetText(context, id), importance);
        // Wear OS shows a notification over the screen only when its channel makes itself heard ("Not alerting: Notification is
        // not noisy"), though a ringing alarm vibrates by itself until it is stopped.
        channel.EnableVibration(importance == NotificationImportance.High);
        channel.SetSound(null, null);
        NotificationManager.FromContext(context)!.CreateNotificationChannel(channel);
    }

    private static string GetText(Context context, string name)
    {
        return context.GetString(context.Resources!.GetIdentifier(name, "string", context.PackageName));
    }

    private static int GetIcon(Context context)
    {
        return context.ApplicationInfo!.Icon != 0 ? context.ApplicationInfo.Icon : Android.Resource.Drawable.IcDialogInfo;
    }
}
