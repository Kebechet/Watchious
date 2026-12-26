namespace Watchious.Messaging;

/// <summary>
/// What the app does with a file from the phone's TransferFileAsync, also when the watch started the app only for that.
/// </summary>
/// <remarks>
/// <code>
/// builder.Services.AddPhoneFileHandler&lt;Recordings&gt;();
/// </code>
/// As with IPhoneMessageHandler, it runs without a page and gets the same file again at the next start of the app if it throws.
/// </remarks>
public interface IPhoneFileHandler
{
    /// <summary>The phone's TransferFileAsync sent a file.</summary>
    /// <param name="file">The file.</param>
    /// <param name="cancellationToken">The watch wants the app to stop.</param>
    /// <returns>A task that ends with the app's work.</returns>
    Task OnFileReceivedAsync(PhoneFile file, CancellationToken cancellationToken);
}

/// <summary>A file from the phone.</summary>
/// <param name="Path">Where it is in the app's own data folder. It stays there until the app moves or deletes it.</param>
/// <param name="Name">The name that it had on the phone.</param>
/// <param name="Metadata">What the phone sent with it.</param>
public sealed record PhoneFile(string Path, string Name, IReadOnlyDictionary<string, string> Metadata);

/// <summary>What IPhoneMessaging.FileReceived tells.</summary>
/// <param name="file">The file.</param>
public sealed class PhoneFileReceivedEventArgs(PhoneFile file) : EventArgs
{
    /// <summary>The file.</summary>
    public PhoneFile File { get; } = file;
}
