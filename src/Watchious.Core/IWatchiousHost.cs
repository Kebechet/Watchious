namespace Watchious;

public interface IWatchiousHost
{
    // The patches of one render batch (see Protocol.PatchOperation). The span is valid only during the call.
    // Batches must be applied in the order they arrive. The task completes when the batch is on the display: until
    // then the renderer keeps the event handler ids the batch replaces, which the controls still on the display send
    // (as Blazor's own renderers wait for their browser). It fails, with the reason, when the host can't apply the batch;
    // the renderer then sends the whole tree again.
    Task ApplyPatches(ReadOnlySpan<byte> patches);

    // Shows the user that something failed: the exception in a Debug build, only a short message in a Release build.
    void ReportError(Exception exception);
}
