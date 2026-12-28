using Android.App;
using Android.Content;
using AndroidX.Core.App;
using AndroidX.Wear.Ongoing;
using Watchious.Essentials;
using AndroidChannel = Android.App.NotificationChannel;

namespace Watchious.Hosts.WearOS.Essentials;

// What the watch shows of a session: an ongoing activity on the watch face while it runs, and the ringing alarm. Listening to the
// location in the background and recording there have an ongoing activity too.
internal static class WearOSSessionNotifications
{
    // Next to the workout's (WatchiousWorkoutService).
    public const int OngoingId = 7302;

    public const int LocationId = 7304;

    public const int RecordingId = 7305;

    private const int AlarmId = 7303;
    private const string SessionChannelId = "watchious_session";
    private const string AlarmChannelId = "watchious_alarm";
    private const string LocationChannelId = "watchious_location";
    private const string RecordingChannelId = "watchious_recording";

    public static Notification CreateOngoing(Context context, WatchiousTexts texts, RuntimeSessionRequest? request)
    {
        return CreateOngoing(context, OngoingId, SessionChannelId, texts.Session, request?.Text, request?.Route);
    }

    public static Notification CreateOngoingLocation(Context context, WatchiousTexts texts, string? text, string? route)
    {
        return CreateOngoing(context, LocationId, LocationChannelId, texts.Location, text, route);
    }

    public static Notification CreateOngoingRecording(Context context, WatchiousTexts texts, string? text, string? route)
    {
        return CreateOngoing(context, RecordingId, RecordingChannelId, texts.Recording, text, route);
    }

    // Comes over what the user does. Android phones let an alarm open its app (setFullScreenIntent), but Wear OS doesn't:
    // https://developer.android.com/training/wearables/notifications/creating
    public static void ShowAlarm(Context context, WatchiousTexts texts, RuntimeSessionRequest request)
    {
        CreateChannel(context, AlarmChannelId, texts.Alarm, NotificationImportance.High);
        var open = CreateOpenIntent(context, request);
        var stop = WatchiousSessionService.CreateStopIntent(context);
        var notification = CreateBuilder(context, AlarmChannelId, request.Text, open)
            .SetCategory(NotificationCompat.CategoryAlarm)!
            .SetPriority(NotificationCompat.PriorityMax)!
            .AddAction(0, texts.StopAlarm, stop)!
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
        return CreateOpenIntent(context, SessionChannelId, request?.Route);
    }

    private static Notification CreateOngoing(Context context, int id, string channelId, string channelName, string? text, string? route)
    {
        CreateChannel(context, channelId, channelName, NotificationImportance.Low);
        var open = CreateOpenIntent(context, channelId, route);
        // Android may otherwise show it only after ten seconds:
        // https://developer.android.com/about/versions/12/behavior-changes-all#foreground-service-notification-delay
        var builder = CreateBuilder(context, channelId, text, open)
            .SetForegroundServiceBehavior(NotificationCompat.ForegroundServiceImmediate)!;
        using var ongoing = new OngoingActivity.Builder(context, id, builder);
        ongoing.SetStaticIcon(WearOSSmallIcon.Get(context));
        ongoing.SetTouchIntent(open);
        if (text is not null)
        {
            using var status = new Status.Builder();
            status.AddTemplate(text);
            ongoing.SetStatus(status.Build());
        }

        ongoing.Build()!.Apply(context);
        return builder.Build()!;
    }

    private static PendingIntent CreateOpenIntent(Context context, string identifier, string? route)
    {
        using var intent = context.PackageManager!.GetLaunchIntentForPackage(context.PackageName!)!;
        intent.PutExtra(WatchiousActivity.RouteExtra, route);
        // Android takes PendingIntents that differ only in their extras for the same one.
        intent.SetIdentifier(identifier);
        return PendingIntent.GetActivity(context, 0, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }

    private static NotificationCompat.Builder CreateBuilder(Context context, string channelId, string? text, PendingIntent open)
    {
        return new NotificationCompat.Builder(context, channelId)
            .SetSmallIcon(WearOSSmallIcon.Get(context))!
            .SetContentTitle(context.ApplicationInfo!.LoadLabel(context.PackageManager!))!
            .SetContentText(text)!
            .SetContentIntent(open)!
            .SetVisibility(NotificationCompat.VisibilityPublic)!
            .SetOngoing(true)!;
    }

    private static void CreateChannel(Context context, string id, string name, NotificationImportance importance)
    {
        using var channel = new AndroidChannel(id, name, importance);
        // Wear OS shows a notification over the screen only when its channel makes itself heard ("Not alerting: Notification is
        // not noisy"), though a ringing alarm vibrates by itself until it is stopped.
        channel.EnableVibration(importance == NotificationImportance.High);
        channel.SetSound(null, null);
        NotificationManager.FromContext(context)!.CreateNotificationChannel(channel);
    }
}
