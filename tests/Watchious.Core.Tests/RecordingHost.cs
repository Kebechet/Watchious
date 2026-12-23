namespace Watchious.Core.Tests;

public sealed class RecordingHost : IWatchiousHost
{
    public List<byte[]> RawBatches { get; } = [];

    public List<List<Patch>> Batches { get; } = [];

    // What reached the host itself: exceptions no error boundary caught.
    public List<Exception> ReportedErrors { get; } = [];

    // Everything a user would see as an error, a page's error state included.
    public List<Exception> Errors => [.. ReportedErrors, .. Tree.ShownErrors];

    public HostTree Tree { get; } = new();

    public UiNode LastTree => Tree.Root;

    public List<Patch> LastBatch => Batches[^1];

    public UiNode Button(string text)
    {
        return LastTree.Descendants().Single(node => node.Type == "Button" && node.Content == text);
    }

    public Task ApplyPatches(ReadOnlySpan<byte> patches)
    {
        RawBatches.Add(patches.ToArray());
        var batch = Patch.ReadAll(patches);
        Batches.Add(batch);
        Tree.Apply(batch);
        return Task.CompletedTask;
    }

    public void ReportError(Exception exception)
    {
        ReportedErrors.Add(exception);
    }
}
