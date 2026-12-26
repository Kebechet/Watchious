namespace Watchious.Push;

/// <summary>
/// Push notifications from the app's server, through Apple's push service (APNs) on watchOS and Firebase Cloud Messaging on
/// Wear OS. Showing one needs ILocalNotifications.RequestPermissionAsync, as the app's own notifications do.
/// </summary>
public interface IPushNotifications
{
    /// <summary>Whether pushes can come here. True on both watches, false in the preview.</summary>
    bool IsSupported { get; }

    /// <summary>
    /// Asks the watch for the token that the app's server pushes to. It can change, so call this at each start of the app and
    /// send the server what it returns.
    /// </summary>
    /// <param name="cancellationToken">Stops waiting for the token.</param>
    /// <returns>On watchOS the APNs device token as hexadecimal digits, on Wear OS the Firebase installation ID.</returns>
    /// <exception cref="Essentials.FeatureNotSupportedException">IsSupported is false.</exception>
    Task<string> RegisterAsync(CancellationToken cancellationToken = default);

    /// <summary>Ends the pushes, such as after the user signed out.</summary>
    /// <returns>A task that ends once no push comes any more.</returns>
    Task UnregisterAsync();

    /// <summary>The token has changed while the app runs.</summary>
    event EventHandler<PushTokenChangedEventArgs>? TokenChanged;

    /// <summary>A push came, for a page that is open: as IPushHandler.OnReceivedAsync, and raised after the handlers.</summary>
    event EventHandler<PushReceivedEventArgs>? NotificationReceived;
}

/// <summary>What the app does with a push, also when the watch started the app only for that.</summary>
/// <remarks>
/// <code>
/// builder.Services.AddPushHandler&lt;ChatPushes&gt;();
/// </code>
/// It gets the app's services through its constructor and runs without a page, on a thread pool thread. It has a few seconds:
/// for a longer download use IBackgroundTransfers.
/// </remarks>
public interface IPushHandler
{
    /// <summary>A push came.</summary>
    /// <remarks>
    /// A push with only data always comes here. An alert comes here only while the app is on the screen; otherwise the watch
    /// shows it without the app.
    /// </remarks>
    /// <param name="message">What the server sent.</param>
    /// <param name="cancellationToken">The watch wants the app to stop.</param>
    /// <returns>A task that ends with the app's work.</returns>
    Task OnReceivedAsync(PushMessage message, CancellationToken cancellationToken);

    /// <summary>The watch gave the app another token. Send it to the server.</summary>
    /// <param name="token">The new token.</param>
    /// <param name="cancellationToken">The watch wants the app to stop.</param>
    /// <returns>A task that ends with the app's work.</returns>
    Task OnTokenChangedAsync(string token, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}

/// <summary>What the server sent.</summary>
/// <param name="Title">The notification's title. Null for a push with only data.</param>
/// <param name="Body">The notification's text. Null for a push with only data.</param>
/// <param name="Data">The server's own values; one that isn't text is JSON.</param>
public sealed record PushMessage(string? Title, string? Body, IReadOnlyDictionary<string, string> Data);

/// <summary>What IPushNotifications.TokenChanged tells.</summary>
/// <param name="token">The new token.</param>
public sealed class PushTokenChangedEventArgs(string token) : EventArgs
{
    /// <summary>The new token.</summary>
    public string Token { get; } = token;
}

/// <summary>What IPushNotifications.NotificationReceived tells.</summary>
/// <param name="message">What the server sent.</param>
public sealed class PushReceivedEventArgs(PushMessage message) : EventArgs
{
    /// <summary>What the server sent.</summary>
    public PushMessage Message { get; } = message;
}
