namespace Watchious.Messaging;

// What the app does with a file from the phone's TransferFileAsync, also when the watch started the app only for that:
//     builder.Services.AddPhoneFileHandler<Recordings>();
// As with IPhoneMessageHandler, it runs without a page and gets the same file again at the next start of the app if it throws.
public interface IPhoneFileHandler
{
    Task OnFileReceivedAsync(PhoneFile file, CancellationToken cancellationToken);
}

// Path is in the app's own data folder, and the file stays there until the app moves or deletes it. Name is the one it had on
// the phone.
public sealed record PhoneFile(string Path, string Name, IReadOnlyDictionary<string, string> Metadata);

public sealed class PhoneFileReceivedEventArgs(PhoneFile file) : EventArgs
{
    public PhoneFile File { get; } = file;
}
