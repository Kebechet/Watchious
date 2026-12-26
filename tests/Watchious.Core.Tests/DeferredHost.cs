namespace Watchious.Core.Tests;

// A host like the SwiftUI one, or the Compose one called off the main thread: it applies a batch later, when its
// main thread gets to it, and only then confirms it.
internal sealed class DeferredHost : IWatchiousHost
{
    private readonly Queue<(byte[] Patches, TaskCompletionSource Applied)> _pending = new();
    private readonly List<Exception> _reportedErrors = [];

    public HostTree Tree { get; } = new();

    // How many of the next batches break in the middle.
    public int BatchesToBreak { get; set; }

    public int PendingCount
    {
        get
        {
            lock (_pending)
            {
                return _pending.Count;
            }
        }
    }

    public List<Exception> Errors => [.. _reportedErrors, .. Tree.ShownErrors];

    public UiNode Button(string text)
    {
        return Tree.Root.Descendants().Single(node => node.Type == "Button" && node.Content == text);
    }

    public async Task WaitForBatchAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (PendingCount == 0)
        {
            await Task.Delay(10, timeout.Token);
        }
    }

    public Task ApplyPatches(ReadOnlySpan<byte> patches)
    {
        var applied = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_pending)
        {
            _pending.Enqueue((patches.ToArray(), applied));
        }

        return applied.Task;
    }

    // Not what the renderer sends in the meantime, such as the redraw after a batch that breaks.
    public void ApplyPending()
    {
        for (var count = PendingCount; count > 0; count--)
        {
            (byte[] Patches, TaskCompletionSource Applied) batch;
            lock (_pending)
            {
                batch = _pending.Dequeue();
            }

            try
            {
                var patches = Patch.ReadAll(batch.Patches);
                if (BatchesToBreak > 0)
                {
                    BatchesToBreak--;
                    Tree.ApplyFirstHalf(patches);
                }

                Tree.Apply(patches);
                batch.Applied.SetResult();
            }
            catch (Exception exception)
            {
                batch.Applied.SetException(exception);
            }
        }
    }

    public void ReportError(Exception exception)
    {
        _reportedErrors.Add(exception);
    }
}
