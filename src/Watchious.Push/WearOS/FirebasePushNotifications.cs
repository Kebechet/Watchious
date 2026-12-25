using System.Diagnostics.CodeAnalysis;
using Android.App;
using Android.Content;
using Android.Gms.Extensions;
using Firebase;
using Firebase.Messaging;
using Watchious.Essentials;

// The app asks for its token itself (RegisterAsync); Firebase would otherwise make one at the first start of the app.
[assembly: MetaData("firebase_messaging_auto_init_enabled", Value = "false")]
// Firebase replaces its registration tokens with installation IDs:
// https://firebase.google.com/docs/cloud-messaging/migrate/tokens-to-fids
[assembly: MetaData("firebase_messaging_installation_id_enabled", Value = "true")]
[assembly: MetaData("com.google.firebase.messaging.default_notification_channel_id", Value = Watchious.Push.WearOS.FirebasePushNotifications.ChannelId)]

namespace Watchious.Push.WearOS;

internal sealed class FirebasePushNotifications : IPushNotifications
{
    // The channel that the Wear OS host makes for the app's own notifications.
    public const string ChannelId = "watchious_notifications";

    private readonly PushReceiver _receiver;
    private readonly WatchiousTexts _texts;

    // Firebase gives the token to the service, not to who asked. Everyone who waits shares this until it comes, so that one
    // that gives up doesn't take the token from the others.
    private static TaskCompletionSource<string>? _registration;

    // Only Android names the service, so a release build would trim it, and with it its entry in the manifest.
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(WatchiousFirebaseService))]
    public FirebasePushNotifications(PushReceiver receiver, WatchiousTexts texts)
    {
        _receiver = receiver;
        _texts = texts;
    }

    public event EventHandler<PushTokenChangedEventArgs>? TokenChanged
    {
        add => _receiver.TokenChanged += value;
        remove => _receiver.TokenChanged -= value;
    }

    public event EventHandler<PushReceivedEventArgs>? NotificationReceived
    {
        add => _receiver.NotificationReceived += value;
        remove => _receiver.NotificationReceived -= value;
    }

    public bool IsSupported => true;

    public async Task<string> RegisterAsync(CancellationToken cancellationToken)
    {
        ThrowIfNoFirebaseProject();
        CreateChannel();
        var registration = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        registration = Interlocked.CompareExchange(ref _registration, registration, null) ?? registration;
        // Kept by Firebase, which from now on also tells of a new token at a later start.
        FirebaseMessaging.Instance.AutoInitEnabled = true;
        await FirebaseMessaging.Instance.Register().AsAsync().WaitAsync(cancellationToken);
        return await registration.Task.WaitAsync(cancellationToken);
    }

    public async Task UnregisterAsync()
    {
        ThrowIfNoFirebaseProject();
        FirebaseMessaging.Instance.AutoInitEnabled = false;
        await FirebaseMessaging.Instance.Unregister().AsAsync();
        _receiver.ForgetToken();
    }

    public static void OnToken(string token)
    {
        Interlocked.Exchange(ref _registration, null)?.TrySetResult(token);
    }

    private static void ThrowIfNoFirebaseProject()
    {
        if (FirebaseApp.GetApps(Application.Context).Count == 0)
        {
            throw new InvalidOperationException("The app has no Firebase project: put the google-services.json of the Firebase console into Platforms/WearOS, for this app's ApplicationId.");
        }
    }

    // As the host does it before the first notification of the app. Without it, Firebase shows an alert in a channel of its own,
    // which doesn't vibrate.
    private void CreateChannel()
    {
        using var channel = new Android.App.NotificationChannel(ChannelId, _texts.Notifications, NotificationImportance.High);
        channel.EnableVibration(true);
        NotificationManager.FromContext(Application.Context)!.CreateNotificationChannel(channel);
    }
}

[Service(Exported = false)]
[IntentFilter(["com.google.firebase.MESSAGING_EVENT"])]
internal sealed class WatchiousFirebaseService : FirebaseMessagingService
{
    private const string LogTag = "Watchious";
    private const string RouteKey = "watchious_route";

    // On a thread of Firebase, and the process may end when these return, so they wait for the app's handlers.
    public override void OnRegistered(string installationId)
    {
        FirebasePushNotifications.OnToken(installationId);
        Wait(receiver => receiver.HandleTokenAsync(installationId));
    }

    public override void OnMessageReceived(RemoteMessage message)
    {
        var alert = message.GetNotification();
        var data = new Dictionary<string, string>(message.Data);
        // Without the permission, ShowAsync would ask the user for it, in the middle of whatever they do.
        var isAllowed = NotificationManager.FromContext(this)!.AreNotificationsEnabled();
        Wait(async receiver =>
        {
            if (alert is not null && isAllowed)
            {
                await receiver.ShowAsync(CreateNotification(message, alert, data));
            }

            await receiver.HandleAsync(new PushMessage(alert?.Title, alert?.Body, data));
        });
    }

    private static LocalNotification CreateNotification(RemoteMessage message, RemoteMessage.Notification alert, Dictionary<string, string> data)
    {
        // Java's hash is the same in every process, so that a push replaces the one with the same tag.
        using var key = new Java.Lang.String(alert.Tag ?? message.MessageId ?? "");
        return new LocalNotification(key.GetHashCode() & int.MaxValue, alert.Title ?? "", alert.Body)
        {
            ChannelId = alert.ChannelId,
            Route = data.GetValueOrDefault(RouteKey),
            Data = data,
        };
    }

    private static void Wait(Func<PushReceiver, Task> handle)
    {
        try
        {
            Task.Run(async () => await handle(await PushReceiver.WaitForStartAsync())).GetAwaiter().GetResult();
        }
        catch (Exception exception)
        {
            Android.Util.Log.Error(LogTag, $"A push got lost: {exception}");
        }
    }
}
