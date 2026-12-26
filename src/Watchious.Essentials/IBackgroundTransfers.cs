namespace Watchious.Essentials;

/// <summary>
/// Downloads and uploads that go on while the app is suspended or closed. The app's IBackgroundTransferHandler hears how each
/// ended.
/// </summary>
public interface IBackgroundTransfers
{
    /// <summary>
    /// Whether this device can transfer files while the app is closed. True on both watches and in the preview.
    /// </summary>
    bool IsSupported { get; }

    /// <summary>Downloads a file.</summary>
    /// <remarks>The file is at destinationPath, in place of one that was there, once all of it has come.</remarks>
    /// <param name="uri">The address of the file.</param>
    /// <param name="destinationPath">Where the file goes on the watch.</param>
    /// <param name="options">What the request needs besides.</param>
    /// <returns>The id of the transfer.</returns>
    Task<string> EnqueueDownloadAsync(Uri uri, string destinationPath, BackgroundTransferOptions? options = null);

    /// <summary>Uploads a file, as the body of the request.</summary>
    /// <remarks>It has to stay there until the transfer has ended.</remarks>
    /// <param name="uri">The address on the server.</param>
    /// <param name="filePath">The file on the watch.</param>
    /// <param name="options">What the request needs besides.</param>
    /// <returns>The id of the transfer.</returns>
    Task<string> EnqueueUploadAsync(Uri uri, string filePath, BackgroundTransferOptions? options = null);

    /// <summary>The transfers that haven't ended yet.</summary>
    /// <returns>The transfers.</returns>
    Task<IReadOnlyList<BackgroundTransfer>> GetPendingAsync();

    /// <summary>Stops a transfer. No handler hears of a cancelled one.</summary>
    /// <param name="id">The id of the transfer.</param>
    /// <returns>A task that ends once it is cancelled.</returns>
    Task CancelAsync(string id);
}

/// <summary>What a download or upload needs besides its address and its file.</summary>
public sealed record BackgroundTransferOptions
{
    /// <summary>
    /// The headers of the request, such as Authorization. They are kept on the watch until the transfer has ended.
    /// </summary>
    public IReadOnlyDictionary<string, string>? Headers { get; init; }

    /// <summary>The method of an upload: POST when null.</summary>
    public string? Method { get; init; }

    /// <summary>Waits for a network that isn't paid by the amount of data, such as Wi-Fi.</summary>
    public bool RequiresUnmeteredNetwork { get; init; }
}

/// <summary>A download or upload.</summary>
/// <param name="Id">The id that IBackgroundTransfers returned for it.</param>
/// <param name="Uri">The address on the server.</param>
/// <param name="FilePath">The file on the watch.</param>
/// <param name="IsUpload">Whether the file goes to the server.</param>
public sealed record BackgroundTransfer(string Id, Uri Uri, string FilePath, bool IsUpload);

/// <summary>How a transfer ended.</summary>
/// <param name="Transfer">The transfer.</param>
/// <param name="StatusCode">
/// The server's answer, or null when there was none. The watch tries again on its own after a lost connection, but not after an
/// answer such as 500.
/// </param>
/// <param name="Error">What went wrong, or null.</param>
public sealed record BackgroundTransferResult(BackgroundTransfer Transfer, int? StatusCode, string? Error)
{
    /// <summary>Whether the server answered with a success and the file was transferred.</summary>
    public bool IsSuccess => Error is null && StatusCode is >= 200 and <= 299;
}

/// <summary>What the app does when a transfer has ended.</summary>
/// <remarks>
/// <code>
/// builder.AddBackgroundTransferHandler&lt;UploadFinished&gt;();
/// </code>
/// It gets the app's services through its constructor and runs without a page, on a thread pool thread, also when the watch
/// started the app for it. If the app ends meanwhile, the handler is called again for the same transfer.
/// </remarks>
public interface IBackgroundTransferHandler
{
    /// <summary>A transfer has ended.</summary>
    /// <param name="result">How it ended.</param>
    /// <param name="cancellationToken">The watch wants the app to stop.</param>
    /// <returns>A task that ends with the app's work.</returns>
    Task OnFinishedAsync(BackgroundTransferResult result, CancellationToken cancellationToken);
}
