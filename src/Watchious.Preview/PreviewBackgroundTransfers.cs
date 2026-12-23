using System.Collections.Concurrent;
using Watchious.Essentials;

namespace Watchious.Preview;

// Runs each transfer at once, and once.
internal sealed class PreviewBackgroundTransfers(BackgroundTransferResults results) : IBackgroundTransfers, IDisposable
{
    private readonly HttpClient _client = new();
    private readonly ConcurrentDictionary<string, (BackgroundTransfer Transfer, CancellationTokenSource Cancellation)> _running = new();

    public bool IsSupported => true;

    public Task<string> EnqueueDownloadAsync(Uri uri, string destinationPath, BackgroundTransferOptions? options)
    {
        return Task.Run(() => Start(BackgroundTransferRequest.CreateDownload(uri, destinationPath, options)));
    }

    public Task<string> EnqueueUploadAsync(Uri uri, string filePath, BackgroundTransferOptions? options)
    {
        return Task.Run(() => Start(BackgroundTransferRequest.CreateUpload(uri, filePath, options)));
    }

    public Task<IReadOnlyList<BackgroundTransfer>> GetPendingAsync()
    {
        return Task.FromResult<IReadOnlyList<BackgroundTransfer>>([.. _running.Values.Select(running => running.Transfer)]);
    }

    public Task CancelAsync(string id)
    {
        if (_running.TryRemove(id, out var running))
        {
            running.Cancellation.Cancel();
        }

        return Task.CompletedTask;
    }

    public void Dispose()
    {
        foreach (var id in _running.Keys)
        {
            _ = CancelAsync(id);
        }

        _client.Dispose();
    }

    private string Start(BackgroundTransferRequest request)
    {
        var id = request.Transfer.Id;
        var cancellation = new CancellationTokenSource();
        _running[id] = (request.Transfer, cancellation);
        _ = RunAsync(request, cancellation);
        return id;
    }

    private async Task RunAsync(BackgroundTransferRequest request, CancellationTokenSource cancellation)
    {
        var transfer = new HttpTransfer(_client, Path.Combine(Path.GetTempPath(), "watchious-transfers"));
        BackgroundTransferResult result;
        try
        {
            result = await transfer.RunAsync(request, cancellation.Token);
        }
        catch (Exception exception)
        {
            transfer.DeletePartialFile(request.Transfer.Id);
            result = new BackgroundTransferResult(request.Transfer, StatusCode: null, exception.Message);
        }

        var isCancelled = !_running.TryRemove(request.Transfer.Id, out _);
        if (!isCancelled)
        {
            await results.HandleAsync(result, cancellation.Token);
        }
    }
}
