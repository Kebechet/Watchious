using System.Collections.Concurrent;
using System.Text;
using Watchious.Hosts.watchOS.Essentials;

namespace Watchious.Hosts.watchOS;

// The Swift side copies the bytes before the callback returns, so the pinned buffer only has to live for
// the duration of the call.
internal sealed unsafe class NativeWatchiousHost : IWatchiousHost
{
    private readonly delegate* unmanaged<byte*, int, void> _applyPatches;
    private readonly delegate* unmanaged<byte*, int, void> _reportError;
    private readonly ConcurrentQueue<TaskCompletionSource> _pendingBatches = new();

    public NativeWatchiousHost(
        delegate* unmanaged<byte*, int, void> applyPatches,
        delegate* unmanaged<byte*, int, void> reportError)
    {
        _applyPatches = applyPatches;
        _reportError = reportError;
    }

    public Task ApplyPatches(ReadOnlySpan<byte> patches)
    {
        var applied = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingBatches.Enqueue(applied);
        fixed (byte* pointer = patches)
        {
            _applyPatches(pointer, patches.Length);
        }

        return applied.Task;
    }

    // The SwiftUI host answers for each batch, in the order they came: once it shows it (watchious_patches_applied), or
    // that it couldn't apply it (watchious_patches_failed).
    public void OnPatchesApplied()
    {
        if (_pendingBatches.TryDequeue(out var applied))
        {
            applied.TrySetResult();
        }
    }

    public void OnPatchesFailed(string error)
    {
        if (_pendingBatches.TryDequeue(out var applied))
        {
            applied.TrySetException(new InvalidOperationException(error));
        }
    }

    public void ReportError(Exception exception)
    {
        var isDebugBuild = WatchOSNative.IsDebugBuild() != 0;
        var details = isDebugBuild ? Encoding.UTF8.GetBytes(exception.ToString()) : [];
        // An empty array gives a null pointer.
        fixed (byte* pointer = details)
        {
            _reportError(pointer, details.Length);
        }
    }
}
