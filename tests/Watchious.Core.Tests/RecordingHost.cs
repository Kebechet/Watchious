namespace Watchious.Core.Tests;

internal sealed class RecordingHost : IWatchiousHost
{
    private readonly Lock _lock = new();

    public List<byte[]> RawBatches { get; } = [];

    public List<List<Patch>> Batches { get; } = [];

    // What reached the host itself: exceptions no error boundary caught.
    public List<Exception> ReportedErrors { get; } = [];

    // Everything a user would see as an error, a page's error state included.
    public List<Exception> Errors => [.. ReportedErrors, .. Tree.ShownErrors];

    public HostTree Tree { get; } = new();

    // How many of the next batches break in the middle.
    public int BatchesToBreak { get; set; }

    public UiNode LastTree => Tree.Root;

    public List<Patch> LastBatch => Batches[^1];

    public UiNode Button(string text)
    {
        return LastTree.Descendants().Single(node => node.Type == "Button" && node.Content == text);
    }

    // For a test that looks at the tree while the app may still draw on another thread.
    public T Read<T>(Func<UiNode, T> read)
    {
        lock (_lock)
        {
            return read(LastTree);
        }
    }

    public Task ApplyPatches(ReadOnlySpan<byte> patches)
    {
        lock (_lock)
        {
            return Apply(patches);
        }
    }

    private Task Apply(ReadOnlySpan<byte> patches)
    {
        RawBatches.Add(patches.ToArray());
        var batch = Patch.ReadAll(patches);
        Batches.Add(batch);
        var isBroken = BatchesToBreak > 0;
        try
        {
            if (isBroken)
            {
                BatchesToBreak--;
                Tree.ApplyFirstHalf(batch);
            }

            Tree.Apply(batch);
            return Task.CompletedTask;
        }
        catch (Exception exception)
        {
            // The renderer recovers from a batch no host could apply, which would hide its own mistake.
            if (!isBroken)
            {
                ReportedErrors.Add(exception);
            }

            return Task.FromException(exception);
        }
    }

    public void ReportError(Exception exception)
    {
        ReportedErrors.Add(exception);
    }
}
