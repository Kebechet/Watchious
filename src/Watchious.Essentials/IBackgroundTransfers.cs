namespace Watchious.Essentials;

// Downloads and uploads that go on while the app is suspended or closed. The app's IBackgroundTransferHandler hears how each
// ended.
public interface IBackgroundTransfers
{
    bool IsSupported { get; }

    // Returns the id of the transfer. The file is at destinationPath, in place of one that was there, once all of it has come.
    Task<string> EnqueueDownloadAsync(Uri uri, string destinationPath, BackgroundTransferOptions? options = null);

    // Sends the file as the body of the request. It has to stay there until the transfer has ended.
    Task<string> EnqueueUploadAsync(Uri uri, string filePath, BackgroundTransferOptions? options = null);

    Task<IReadOnlyList<BackgroundTransfer>> GetPendingAsync();

    // No handler hears of a cancelled transfer.
    Task CancelAsync(string id);
}

public sealed record BackgroundTransferOptions
{
    // Such as Authorization. They are kept on the watch until the transfer has ended.
    public IReadOnlyDictionary<string, string>? Headers { get; init; }

    // Of an upload: POST when null.
    public string? Method { get; init; }

    // Waits for a network that isn't paid by the amount of data, such as Wi-Fi.
    public bool RequiresUnmeteredNetwork { get; init; }
}

public sealed record BackgroundTransfer(string Id, Uri Uri, string FilePath, bool IsUpload);

// StatusCode is the server's answer, or null when there was none. The watch tries again on its own after a lost connection, but
// not after an answer such as 500.
public sealed record BackgroundTransferResult(BackgroundTransfer Transfer, int? StatusCode, string? Error)
{
    public bool IsSuccess => Error is null && StatusCode is >= 200 and <= 299;
}

// What the app does when a transfer has ended:
//     builder.AddBackgroundTransferHandler<UploadFinished>();
// It gets the app's services through its constructor and runs without a page, on a thread pool thread, also when the watch
// started the app for it. If the app ends meanwhile, the handler is called again for the same transfer.
public interface IBackgroundTransferHandler
{
    Task OnFinishedAsync(BackgroundTransferResult result, CancellationToken cancellationToken);
}
