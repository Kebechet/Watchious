namespace Watchious.Messaging;

// What the app does with what the phone sends, also when the watch started the app only for that:
//     builder.Services.AddPhoneMessageHandler<Settings>();
// It gets the app's services through its constructor and runs without a page, on a thread pool thread. It has a few seconds.
public interface IPhoneMessageHandler
{
    // From the phone's TransferUserInfoAsync, in the order it was sent. If this throws, the same one comes again at the next
    // start of the app, so that nothing gets lost. For the same reason one may, rarely, come twice.
    Task OnUserInfoReceivedAsync(IReadOnlyDictionary<string, string> userInfo, CancellationToken cancellationToken);

    // From the phone's SendMessageAsync. Wear OS starts a closed app for it; to a closed watchOS app the phone can't send a
    // message.
    Task OnMessageReceivedAsync(PhoneMessageReceivedEventArgs message, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
