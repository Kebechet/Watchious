namespace Watchious.Messaging;

/// <summary>Messages between the watch app and its phone app.</summary>
/// <remarks>
/// The phone side is Plugin.Maui.WearableMessaging
/// (<see href="https://github.com/Clinical-Support-Systems/Plugin.Maui.WearableMessaging" />), unchanged: Watchious speaks its
/// formats, the Wearable Data Layer on Wear OS and WatchConnectivity on watchOS. The platforms require that on Wear OS both
/// apps share the applicationId and signing key, and that on watchOS the watch app is the iPhone app's companion.
/// </remarks>
public interface IPhoneMessaging
{
    /// <summary>Whether a message can get to the phone now.</summary>
    /// <remarks>
    /// Wear OS: a phone is connected, which doesn't show whether the phone app is installed. watchOS: the iPhone app can be
    /// reached now (WCSession.isReachable).
    /// </remarks>
    /// <returns>True when it can.</returns>
    Task<bool> IsPhoneReachableAsync();

    /// <summary>Whether the phone app is installed, to tell a user who still has to install it.</summary>
    /// <remarks>
    /// Wear OS: the phone app has to advertise the capability watchious_phone_app in its res/values/wear.xml; without that this
    /// is always false.
    /// </remarks>
    /// <returns>True when it is.</returns>
    Task<bool> IsCompanionAppInstalledAsync();

    /// <summary>Sends a message to the phone app now.</summary>
    /// <param name="message">The message.</param>
    /// <returns>
    /// Wear OS: completes when the Data Layer has sent the message, and fails when it can't. watchOS: completes when
    /// WatchConnectivity has queued it, since for a message without an answer it reports only a failure, which is logged.
    /// </returns>
    Task SendMessageAsync(IReadOnlyDictionary<string, string> message);

    /// <summary>Waits until the phone is reachable and then sends the message, after the ones that already wait.</summary>
    /// <remarks>It waits only as long as the app runs: what must arrive in any case goes with TransferUserInfoAsync.</remarks>
    /// <param name="message">The message.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>A task that ends once it is sent.</returns>
    Task SendMessageWhenReachableAsync(IReadOnlyDictionary<string, string> message, CancellationToken cancellationToken = default);

    /// <summary>Sends a message and waits for the phone's answer.</summary>
    /// <remarks>
    /// An iPhone app answers through the plugin's MessageReceivedEventArgs.ReplyHandler. The plugin has no ReplyHandler on
    /// Android, so an Android phone app answers with a message of its own whose "_replyToId" is this message's "_requestId".
    /// </remarks>
    /// <param name="message">The message.</param>
    /// <param name="timeout">How long to wait. 5 seconds by default, as in the plugin.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="TimeoutException">The phone didn't answer in time.</exception>
    Task<IReadOnlyDictionary<string, string>> SendMessageWithReplyAsync(
        IReadOnlyDictionary<string, string> message,
        TimeSpan? timeout = null);

    /// <summary>Sets the latest state for the phone, which it gets even if it isn't running now.</summary>
    /// <param name="context">The state, in place of the last one.</param>
    /// <returns>A task that ends once the watch has it.</returns>
    Task UpdateApplicationContextAsync(IReadOnlyDictionary<string, string> context);

    /// <summary>
    /// Sends something that has to arrive: every dictionary does, also when the phone is out of range now or the watch app is
    /// closed meanwhile.
    /// </summary>
    /// <remarks>⚠️ On Android the plugin raises UserInfoReceived only for what arrives while the phone app runs.</remarks>
    /// <param name="userInfo">What to send.</param>
    /// <returns>A task that completes when the watch has queued it.</returns>
    Task TransferUserInfoAsync(IReadOnlyDictionary<string, string> userInfo);

    /// <summary>Sends a file, as TransferUserInfoAsync, for what is too big for a dictionary.</summary>
    /// <remarks>
    /// ⚠️ On Android the plugin doesn't store the file it gets; samples/Watchious.Samples.Phone shows how the phone app reads
    /// it from the Data Layer.
    /// </remarks>
    /// <param name="filePath">The file on the watch.</param>
    /// <param name="metadata">What the phone app needs to know about it.</param>
    /// <returns>The transfer, to follow or cancel it.</returns>
    Task<IPhoneFileTransfer> TransferFileAsync(string filePath, IReadOnlyDictionary<string, string>? metadata = null);

    /// <summary>The phone's latest application context. Empty when it has sent none.</summary>
    IReadOnlyDictionary<string, string> ReceivedApplicationContext { get; }

    /// <summary>The phone's SendMessageAsync sent a message, after the app's IPhoneMessageHandlers.</summary>
    /// <remarks>
    /// This event and the ones below are raised on any thread. Subscribers unsubscribe when their page is disposed.
    /// </remarks>
    event EventHandler<PhoneMessageReceivedEventArgs>? MessageReceived;

    /// <summary>
    /// The phone has sent a new application context (ReceivedApplicationContext). Raised after the app's IPhoneMessageHandlers.
    /// </summary>
    event EventHandler? ApplicationContextChanged;

    /// <summary>
    /// What the phone's TransferUserInfoAsync sent, after the app's IPhoneMessageHandlers. In an app without such a handler, it
    /// waits for the first subscriber, also until a later start of the app.
    /// </summary>
    event EventHandler<PhoneUserInfoReceivedEventArgs>? UserInfoReceived;

    /// <summary>
    /// What the phone's TransferFileAsync sent, after the app's IPhoneFileHandlers. Waits for a subscriber as UserInfoReceived
    /// does.
    /// </summary>
    event EventHandler<PhoneFileReceivedEventArgs>? FileReceived;

    /// <summary>The phone can be reached now, or no longer.</summary>
    /// <remarks>
    /// Wear OS: only for a phone app that advertises watchious_phone_app, as for IsCompanionAppInstalledAsync.
    /// </remarks>
    event EventHandler<PhoneReachabilityChangedEventArgs>? ReachabilityChanged;
}

/// <summary>A message from the phone.</summary>
/// <param name="message">What the phone sent.</param>
/// <param name="reply">Sends the answer, or null when the phone doesn't wait for one.</param>
public sealed class PhoneMessageReceivedEventArgs(
    IReadOnlyDictionary<string, string> message,
    Func<IReadOnlyDictionary<string, string>, Task>? reply) : EventArgs
{
    /// <summary>What the phone sent.</summary>
    public IReadOnlyDictionary<string, string> Message { get; } = message;

    /// <summary>Whether the phone waits for an answer (SendMessageWithReplyAsync on the phone).</summary>
    public bool ExpectsReply => reply is not null;

    /// <summary>Sends the answer.</summary>
    /// <param name="answer">The answer.</param>
    /// <returns>A task that ends once it is sent.</returns>
    /// <exception cref="InvalidOperationException">The phone doesn't wait for one (ExpectsReply).</exception>
    public Task ReplyAsync(IReadOnlyDictionary<string, string> answer)
    {
        if (reply is null)
        {
            throw new InvalidOperationException("The phone doesn't wait for an answer to this message.");
        }

        return reply(answer);
    }
}

/// <summary>What IPhoneMessaging.UserInfoReceived tells.</summary>
/// <param name="userInfo">What the phone sent.</param>
public sealed class PhoneUserInfoReceivedEventArgs(IReadOnlyDictionary<string, string> userInfo) : EventArgs
{
    /// <summary>What the phone sent.</summary>
    public IReadOnlyDictionary<string, string> UserInfo { get; } = userInfo;
}

/// <summary>What IPhoneMessaging.ReachabilityChanged tells.</summary>
/// <param name="isReachable">Whether the phone can be reached now.</param>
public sealed class PhoneReachabilityChangedEventArgs(bool isReachable) : EventArgs
{
    /// <summary>Whether the phone can be reached now.</summary>
    public bool IsReachable { get; } = isReachable;
}
