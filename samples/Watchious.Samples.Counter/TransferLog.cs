using Watchious.Essentials;

namespace Watchious.Samples.Counter;

// Notes how each background transfer ended, also when no page is open.
public sealed class TransferLog(IPreferences preferences) : IBackgroundTransferHandler
{
    private const string ResultsKey = "sample_transfer_results";

    public static IReadOnlyList<string> GetResults(IPreferences preferences)
    {
        return preferences.Get(ResultsKey, "")!.Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    public Task OnFinishedAsync(BackgroundTransferResult result, CancellationToken cancellationToken)
    {
        var kind = result.Transfer.IsUpload ? "Upload" : "Download";
        var megabytes = File.Exists(result.Transfer.FilePath) ? new FileInfo(result.Transfer.FilePath).Length / 1_000_000d : 0;
        var line = $"{DateTime.Now:HH:mm:ss} {kind} {result.Error ?? result.StatusCode.ToString()}, {megabytes:0.#} MB";
        preferences.Set(ResultsKey, string.Join('\n', GetResults(preferences).TakeLast(4).Append(line)));
        return Task.CompletedTask;
    }
}
