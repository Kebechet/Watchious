namespace Watchious;

/// <summary>Shows the app: SwiftUI on watchOS, Compose on Wear OS, the preview's page in a browser, or a test.</summary>
public interface IWatchiousHost
{
    /// <summary>Shows the patches of one render batch (see Protocol.PatchOperation).</summary>
    /// <remarks>The span is valid only during the call. Batches must be applied in the order they arrive.</remarks>
    /// <param name="patches">The patches, in Watchious's protocol.</param>
    /// <returns>
    /// A task that completes when the batch is on the display: until then the renderer keeps the event handler ids the batch
    /// replaces, which the controls still on the display send (as Blazor's own renderers wait for their browser). It fails,
    /// with the reason, when the host can't apply the batch; the renderer then sends the whole tree again.
    /// </returns>
    Task ApplyPatches(ReadOnlySpan<byte> patches);

    /// <summary>
    /// Shows the user that something failed: the exception in a Debug build, only a short message in a Release build.
    /// </summary>
    /// <param name="exception">The exception.</param>
    void ReportError(Exception exception);
}
