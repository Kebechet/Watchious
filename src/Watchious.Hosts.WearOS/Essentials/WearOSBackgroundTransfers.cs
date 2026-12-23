using Android.App.Job;
using Android.Content;
using Android.Net;
using Android.OS;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

// One job of JobScheduler per transfer, which carries all of the request. Android ends a job after ten minutes, so a longer
// download goes on in the next one.
internal sealed class WearOSBackgroundTransfers(Context context, ILogger<WearOSBackgroundTransfers> logger) : IBackgroundTransfers
{
    // How long watchOS tries.
    private static readonly TimeSpan LongestTry = TimeSpan.FromDays(7);

    private readonly HttpTransfer _transfer = CreateHttpTransfer(context);

    public bool IsSupported => true;

    public Task<string> EnqueueDownloadAsync(System.Uri uri, string destinationPath, BackgroundTransferOptions? options)
    {
        return Task.Run(() => Enqueue(BackgroundTransferRequest.CreateDownload(uri, destinationPath, options)));
    }

    public Task<string> EnqueueUploadAsync(System.Uri uri, string filePath, BackgroundTransferOptions? options)
    {
        return Task.Run(() => Enqueue(BackgroundTransferRequest.CreateUpload(uri, filePath, options)));
    }

    public Task<IReadOnlyList<BackgroundTransfer>> GetPendingAsync()
    {
        return Task.Run<IReadOnlyList<BackgroundTransfer>>(() =>
        [
            .. WearOSJobs.GetScheduler(context).AllPendingJobs
                .Select(job => job.Extras.GetString(WearOSJobs.TransferKey))
                .OfType<string>()
                .Select(json => BackgroundTransferRequest.FromJson(json).Transfer),
        ]);
    }

    public Task CancelAsync(string id)
    {
        return Task.Run(() =>
        {
            WearOSJobs.GetScheduler(context).Cancel(GetJobId(id));
            _transfer.DeletePartialFile(id);
        });
    }

    // Null when it is worth another try.
    public async Task<BackgroundTransferResult?> RunAsync(BackgroundTransferRequest request, Network? network, CancellationToken cancellationToken)
    {
        try
        {
            using var binding = WearOSNetworks.UseUnlessActive(context, network);
            return await _transfer.RunAsync(request, cancellationToken);
        }
        catch (Exception exception)
        {
            if (cancellationToken.IsCancellationRequested || DateTimeOffset.UtcNow - request.EnqueuedAt < LongestTry)
            {
                logger.LogInformation("The transfer {Id} goes on later: {Reason}", request.Transfer.Id, exception.Message);
                return null;
            }

            _transfer.DeletePartialFile(request.Transfer.Id);
            return new BackgroundTransferResult(request.Transfer, StatusCode: null, exception.Message);
        }
    }

    private static HttpTransfer CreateHttpTransfer(Context context)
    {
        // Android ends a transfer that takes too long, with its job.
        var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        var partialFolder = Path.Combine(context.CacheDir!.AbsolutePath, "watchious-transfers");
        return new HttpTransfer(client, partialFolder, (size, cancellationToken) => WearOSNetworks.UseWifiForAsync(context, size, cancellationToken));
    }

    private string Enqueue(BackgroundTransferRequest request)
    {
        using var extras = new PersistableBundle();
        extras.PutString(WearOSJobs.TransferKey, request.ToJson());
        using var builder = WearOSJobs.CreateJob(context, GetJobId(request.Transfer.Id), extras);
        builder.SetRequiredNetworkType(request.RequiresUnmeteredNetwork ? NetworkType.Unmetered : NetworkType.Any);
        WearOSJobs.Schedule(context, builder, $"the transfer of {request.Transfer.Uri}");
        return request.Transfer.Id;
    }

    private static int GetJobId(string id)
    {
        return WearOSJobs.GetJobId("watchious-transfer:" + id);
    }
}
