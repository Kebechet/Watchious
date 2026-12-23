namespace Watchious.Essentials;

// Takes the end of a transfer from the host to the app's IBackgroundTransferHandlers, and completes when they have.
internal sealed class BackgroundTransferResults(Func<BackgroundTransferResult, CancellationToken, Task> handleAsync)
{
    public Task HandleAsync(BackgroundTransferResult result, CancellationToken cancellationToken)
    {
        return handleAsync(result, cancellationToken);
    }
}
