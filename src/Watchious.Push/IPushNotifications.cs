namespace Watchious.Push;

// Push notifications from the app's server, through Apple's push service (APNs) on watchOS and Firebase Cloud Messaging on
// Wear OS. Showing one needs ILocalNotifications.RequestPermissionAsync, as the app's own notifications do.
public interface IPushNotifications
{
    bool IsSupported { get; }

    // The token that the server pushes to: on watchOS the APNs device token as hexadecimal digits, on Wear OS the Firebase
    // installation ID. It can change, so call this at each start of the app and send the server what it returns.
    Task<string> RegisterAsync(CancellationToken cancellationToken = default);

    // No push comes any more, such as after the user signed out.
    Task UnregisterAsync();

    // The token has changed while the app runs.
    event EventHandler<PushTokenChangedEventArgs>? TokenChanged;

    // As IPushHandler.OnReceivedAsync, for a page that is open. Raised after the handlers.
    event EventHandler<PushReceivedEventArgs>? NotificationReceived;
}

// What the app does with a push, also when the watch started the app only for that:
//     builder.Services.AddPushHandler<ChatPushes>();
// It gets the app's services through its constructor and runs without a page, on a thread pool thread. It has a few seconds: for
// a longer download use IBackgroundTransfers.
public interface IPushHandler
{
    // A push with only data always comes here. An alert comes here only while the app is on the screen; otherwise the watch shows
    // it without the app.
    Task OnReceivedAsync(PushMessage message, CancellationToken cancellationToken);

    // Send the server the new token.
    Task OnTokenChangedAsync(string token, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}

// Title and Body are null for a push with only data. Data has the server's own values; one that isn't text is JSON.
public sealed record PushMessage(string? Title, string? Body, IReadOnlyDictionary<string, string> Data);

public sealed class PushTokenChangedEventArgs(string token) : EventArgs
{
    public string Token { get; } = token;
}

public sealed class PushReceivedEventArgs(PushMessage message) : EventArgs
{
    public PushMessage Message { get; } = message;
}
