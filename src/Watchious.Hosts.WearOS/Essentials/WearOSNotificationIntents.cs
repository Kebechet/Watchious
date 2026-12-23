using Android.App;
using Android.Content;
using Android.OS;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

// The intents of a notification and its actions, and what the user did, read back from them.
internal static class WearOSNotificationIntents
{
    private const string ResponseExtra = "watchious_notification_response";
    private const string SenderExtra = "watchious_notification_sender";
    private const string TextKey = "watchious_notification_text";
    private const string IdKey = "id";
    private const string ActionKey = "action";
    private const string DataKey = "data";

    // PendingIntents that differ only in their extras are the same one to Android, so each kind has its own identifier. It
    // also keeps the routes of a notification and of a workout (WatchiousWorkoutService) apart.
    public static PendingIntent CreateTap(Context context, LocalNotification notification)
    {
        using var intent = CreateActivityIntent(context, notification, actionId: null);
        intent.SetIdentifier("watchious_notification");
        return PendingIntent.GetActivity(context, notification.Id, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }

    public static Notification.Action CreateAction(Context context, LocalNotification notification, NotificationAction action)
    {
        // Android puts the user's text into the intent, which it can do only to a mutable one. Before Android 12 all are.
        var mutability = action.TextInput is null ? PendingIntentFlags.Immutable
            : OperatingSystem.IsAndroidVersionAtLeast(31) ? PendingIntentFlags.Mutable
            : 0;
        var identifier = "watchious_notification_action_" + action.Id;
        PendingIntent pending;
        if (action.OpensApp)
        {
            using var intent = CreateActivityIntent(context, notification, action.Id);
            intent.SetIdentifier(identifier);
            pending = PendingIntent.GetActivity(context, notification.Id, intent, mutability | PendingIntentFlags.UpdateCurrent)!;
        }
        else
        {
            using var intent = new Intent(context, typeof(WatchiousNotificationActionReceiver));
            AddResponse(context, intent, notification, action.Id);
            intent.SetIdentifier(identifier);
            intent.AddFlags(ActivityFlags.ReceiverForeground);
            pending = PendingIntent.GetBroadcast(context, notification.Id, intent, mutability | PendingIntentFlags.UpdateCurrent)!;
        }

        using var builder = new Notification.Action.Builder(icon: null, action.Title, pending);
        if (action.TextInput is not null)
        {
            using var input = new RemoteInput.Builder(TextKey);
            input.SetLabel(action.TextInput.Placeholder ?? action.Title);
            input.SetChoices([.. action.TextInput.SuggestedReplies]);
            builder.AddRemoteInput(input.Build());
        }

        return builder.Build()!;
    }

    // Null when the intent isn't from a notification of this app. The activity is exported, so any app could send it an
    // action such as "delete": only this app can have made the PendingIntent that comes along.
    public static NotificationResponse? Read(Context context, Intent intent)
    {
        var response = intent.GetBundleExtra(ResponseExtra);
        if (response is null || GetSender(intent)?.CreatorPackage != context.PackageName)
        {
            return null;
        }

        var data = response.GetBundle(DataKey);
        var text = RemoteInput.GetResultsFromIntent(intent)?.GetCharSequence(TextKey);
        return new NotificationResponse(
            response.GetInt(IdKey),
            response.GetString(ActionKey),
            text,
            data?.KeySet()?.ToDictionary(key => key, key => data.GetString(key) ?? ""));
    }

    private static Intent CreateActivityIntent(Context context, LocalNotification notification, string? actionId)
    {
        var intent = context.PackageManager!.GetLaunchIntentForPackage(context.PackageName!)!;
        intent.PutExtra(WatchiousActivity.RouteExtra, notification.Route);
        AddResponse(context, intent, notification, actionId);
        return intent;
    }

    private static void AddResponse(Context context, Intent intent, LocalNotification notification, string? actionId)
    {
        using var response = new Bundle();
        response.PutInt(IdKey, notification.Id);
        response.PutString(ActionKey, actionId);
        if (notification.Data is not null)
        {
            using var data = new Bundle();
            foreach (var (key, value) in notification.Data)
            {
                data.PutString(key, value);
            }

            response.PutBundle(DataKey, data);
        }

        intent.PutExtra(ResponseExtra, response);
        using var self = new Intent(context, typeof(WatchiousNotificationActionReceiver));
        intent.PutExtra(SenderExtra, PendingIntent.GetBroadcast(context, 0, self, PendingIntentFlags.Immutable));
    }

    private static PendingIntent? GetSender(Intent intent)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            return intent.GetParcelableExtra(SenderExtra, Java.Lang.Class.FromType(typeof(PendingIntent))) as PendingIntent;
        }

#pragma warning disable CA1422
        return intent.GetParcelableExtra(SenderExtra) as PendingIntent;
#pragma warning restore CA1422
    }
}

// Runs an action that doesn't open the app, also when the app isn't running.
[BroadcastReceiver(Exported = false)]
internal sealed class WatchiousNotificationActionReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        var response = context is null || intent is null ? null : WearOSNotificationIntents.Read(context, intent);
        if (response is not null)
        {
            _ = HandleAsync(response, GoAsync()!);
        }
    }

    private static async Task HandleAsync(NotificationResponse response, PendingResult result)
    {
        await WatchiousProcess.HandleNotificationAsync(response);
        result.Finish();
    }
}
