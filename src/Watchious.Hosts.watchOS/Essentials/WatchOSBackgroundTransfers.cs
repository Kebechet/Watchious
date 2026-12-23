using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Watchious.Essentials;
using Watchious.Hosting;

namespace Watchious.Hosts.watchOS.Essentials;

internal sealed class WatchOSBackgroundTransfers : IBackgroundTransfers
{
    public bool IsSupported => true;

    public Task<string> EnqueueDownloadAsync(Uri uri, string destinationPath, BackgroundTransferOptions? options)
    {
        return Task.Run(() => Enqueue(BackgroundTransferRequest.CreateDownload(uri, destinationPath, options)));
    }

    public Task<string> EnqueueUploadAsync(Uri uri, string filePath, BackgroundTransferOptions? options)
    {
        return Task.Run(() => Enqueue(BackgroundTransferRequest.CreateUpload(uri, filePath, options)));
    }

    public Task<IReadOnlyList<BackgroundTransfer>> GetPendingAsync()
    {
        return Task.Run<IReadOnlyList<BackgroundTransfer>>(() =>
        {
            var json = WatchOSNative.TakeString(WatchOSNative.TransfersPending()) ?? "[]";
            return JsonSerializer.Deserialize(json, BackgroundTransferJsonContext.Default.ListBackgroundTransfer)!;
        });
    }

    public Task CancelAsync(string id)
    {
        WatchOSNative.TransfersCancel(id);
        return Task.CompletedTask;
    }

    private static string Enqueue(BackgroundTransferRequest request)
    {
        WatchOSNative.TransfersEnqueue(request.ToJson());
        return request.Transfer.Id;
    }
}

// The app's side of the host's URLSession delegate. watchOS tells only once that a transfer has ended, so that is kept in a file
// until the app's handlers are done with it.
internal static class WatchOSTransferResults
{
    private static readonly Lock Lock = new();
    private static readonly JsonListFile<BackgroundTransferResult> File = new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Watchious", "background-transfers.json"),
        BackgroundTransferJsonContext.Default.ListBackgroundTransferResult);

    private static CancellationTokenSource _cancellation = new();
    private static WatchiousApp? _app;

    public static void Start(WatchiousApp app)
    {
        _app = app;
        WatchOSNative.TransfersStart();
        List<BackgroundTransferResult> unhandled;
        lock (Lock)
        {
            unhandled = File.Load();
        }

        foreach (var result in unhandled)
        {
            _ = Task.Run(() => HandleAsync(app, result));
        }
    }

    // watchOS may suspend the app once the host knows that the work is done, so that comes last, whatever happens.
    public static async Task HandleAsync(long token, string json)
    {
        try
        {
            var result = JsonSerializer.Deserialize(json, BackgroundTransferJsonContext.Default.BackgroundTransferResult)!;
            lock (Lock)
            {
                File.Save([.. File.Load(), result]);
            }

            if (_app is not null)
            {
                await HandleAsync(_app, result);
            }
        }
        catch (Exception exception)
        {
            _app?.ReportError(exception);
        }
        finally
        {
            WatchOSNative.WorkDone(token);
        }
    }

    // The time that watchOS gave the app is up. What isn't handled is again when the app starts the next time.
    public static void Cancel()
    {
        Interlocked.Exchange(ref _cancellation, new CancellationTokenSource()).Cancel();
    }

    private static async Task HandleAsync(WatchiousApp app, BackgroundTransferResult result)
    {
        var cancellationToken = Volatile.Read(ref _cancellation).Token;
        try
        {
            await app.StartServicesAsync();
            await app.Services.GetRequiredService<BackgroundTransferResults>().HandleAsync(result, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        lock (Lock)
        {
            File.Save([.. File.Load().Where(other => other.Transfer.Id != result.Transfer.Id)]);
        }
    }
}
