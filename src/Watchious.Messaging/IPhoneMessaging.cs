namespace Watchious.Messaging;

// Messages between the watch app and its phone app. The phone side is Plugin.Maui.WearableMessaging
// (https://github.com/Clinical-Support-Systems/Plugin.Maui.WearableMessaging), unchanged: Watchious speaks its
// formats, the Wearable Data Layer on Wear OS and WatchConnectivity on watchOS. The platforms require that on
// Wear OS both apps share the applicationId and signing key, and that on watchOS the watch app is the iPhone app's
// companion.
public interface IPhoneMessaging
{
    // Wear OS: a phone is connected, which doesn't show whether the phone app is installed. watchOS: the iPhone app
    // can be reached now (WCSession.isReachable).
    Task<bool> IsPhoneReachableAsync();

    // Whether the user still has to install the phone app. Wear OS: the phone app has to advertise the capability
    // watchious_phone_app in its res/values/wear.xml; without that this is always false.
    Task<bool> IsCompanionAppInstalledAsync();

    // Wear OS: completes when the Data Layer has sent the message, and fails when it can't. watchOS: completes when
    // WatchConnectivity has queued it, since for a message without an answer it reports only a failure, which is logged.
    Task SendMessageAsync(IReadOnlyDictionary<string, string> message);

    // Waits until the phone is reachable and then sends the message, after the ones that already wait. It waits only as
    // long as the app runs: what must arrive in any case goes with TransferUserInfoAsync.
    Task SendMessageWhenReachableAsync(IReadOnlyDictionary<string, string> message, CancellationToken cancellationToken = default);

    // Waits for the phone's answer, 5 seconds by default as in the plugin. An iPhone app answers through the plugin's
    // MessageReceivedEventArgs.ReplyHandler. The plugin has no ReplyHandler on Android, so an Android phone app answers
    // with a message of its own whose "_replyToId" is this message's "_requestId".
    Task<IReadOnlyDictionary<string, string>> SendMessageWithReplyAsync(
        IReadOnlyDictionary<string, string> message,
        TimeSpan? timeout = null);

    // The latest state for the phone, which it gets even if it isn't running now.
    Task UpdateApplicationContextAsync(IReadOnlyDictionary<string, string> context);

    // Every dictionary arrives, also when the phone is out of range now or the watch app is closed meanwhile. Completes
    // when the watch has queued it. ⚠️ On Android the plugin raises UserInfoReceived only for what arrives while the phone
    // app runs.
    Task TransferUserInfoAsync(IReadOnlyDictionary<string, string> userInfo);

    // As TransferUserInfoAsync, for what is too big for a dictionary. ⚠️ On Android the plugin doesn't store the file it gets;
    // samples/Watchious.Samples.Phone shows how the phone app reads it from the Data Layer.
    Task<IPhoneFileTransfer> TransferFileAsync(string filePath, IReadOnlyDictionary<string, string>? metadata = null);

    // The phone's latest application context.
    IReadOnlyDictionary<string, string> ReceivedApplicationContext { get; }

    // These are raised on any thread. Subscribers unsubscribe when their page is disposed.
    event EventHandler<PhoneMessageReceivedEventArgs>? MessageReceived;

    event EventHandler? ApplicationContextChanged;

    // What the phone's TransferUserInfoAsync sent, after the app's IPhoneMessageHandlers. In an app without such a handler, it
    // waits for the first subscriber, also until a later start of the app.
    event EventHandler<PhoneUserInfoReceivedEventArgs>? UserInfoReceived;

    // What the phone's TransferFileAsync sent, after the app's IPhoneFileHandlers. Waits for a subscriber as UserInfoReceived
    // does.
    event EventHandler<PhoneFileReceivedEventArgs>? FileReceived;

    // Wear OS: only for a phone app that advertises watchious_phone_app, as for IsCompanionAppInstalledAsync.
    event EventHandler<PhoneReachabilityChangedEventArgs>? ReachabilityChanged;
}

public sealed class PhoneMessageReceivedEventArgs(
    IReadOnlyDictionary<string, string> message,
    Func<IReadOnlyDictionary<string, string>, Task>? reply) : EventArgs
{
    public IReadOnlyDictionary<string, string> Message { get; } = message;

    // The phone waits for an answer (SendMessageWithReplyAsync on the phone).
    public bool ExpectsReply => reply is not null;

    public Task ReplyAsync(IReadOnlyDictionary<string, string> answer)
    {
        if (reply is null)
        {
            throw new InvalidOperationException("The phone doesn't wait for an answer to this message.");
        }

        return reply(answer);
    }
}

public sealed class PhoneUserInfoReceivedEventArgs(IReadOnlyDictionary<string, string> userInfo) : EventArgs
{
    public IReadOnlyDictionary<string, string> UserInfo { get; } = userInfo;
}

public sealed class PhoneReachabilityChangedEventArgs(bool isReachable) : EventArgs
{
    public bool IsReachable { get; } = isReachable;
}
