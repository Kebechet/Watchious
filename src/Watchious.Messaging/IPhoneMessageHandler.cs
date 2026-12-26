namespace Watchious.Messaging;

/// <summary>What the app does with what the phone sends, also when the watch started the app only for that.</summary>
/// <remarks>
/// <code>
/// builder.Services.AddPhoneMessageHandler&lt;Settings&gt;();
/// </code>
/// It gets the app's services through its constructor and runs without a page, on a thread pool thread. It has a few seconds.
/// </remarks>
public interface IPhoneMessageHandler
{
    /// <summary>The phone's TransferUserInfoAsync sent something. They come in the order they were sent.</summary>
    /// <remarks>
    /// If this throws, the same one comes again at the next start of the app, so that nothing gets lost. For the same reason
    /// one may, rarely, come twice.
    /// </remarks>
    /// <param name="userInfo">What the phone sent.</param>
    /// <param name="cancellationToken">The watch wants the app to stop.</param>
    /// <returns>A task that ends with the app's work.</returns>
    Task OnUserInfoReceivedAsync(IReadOnlyDictionary<string, string> userInfo, CancellationToken cancellationToken);

    /// <summary>The phone's SendMessageAsync sent a message.</summary>
    /// <remarks>Wear OS starts a closed app for it; to a closed watchOS app the phone can't send a message.</remarks>
    /// <param name="message">The message.</param>
    /// <param name="cancellationToken">The watch wants the app to stop.</param>
    /// <returns>A task that ends with the app's work.</returns>
    Task OnMessageReceivedAsync(PhoneMessageReceivedEventArgs message, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
