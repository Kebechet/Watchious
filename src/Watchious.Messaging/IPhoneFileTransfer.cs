using Watchious.Essentials;

namespace Watchious.Messaging;

/// <summary>A file on its way to the phone. It goes on when the app is closed.</summary>
public interface IPhoneFileTransfer
{
    /// <summary>The file on the watch. Keep it there until Completion.</summary>
    string FilePath { get; }

    /// <summary>How much the phone has, from 0 to 1. Null on Wear OS, which doesn't tell.</summary>
    double? Progress { get; }

    /// <summary>The Progress has changed. Raised on any thread.</summary>
    event EventHandler? ProgressChanged;

    /// <summary>
    /// Ends with the transfer: on watchOS when the phone has the file, on Wear OS when the Data Layer has it, which takes it to
    /// the phone and doesn't tell when.
    /// </summary>
    /// <remarks>Fails when the platform couldn't send it, and is cancelled by Cancel.</remarks>
    Task Completion { get; }

    /// <summary>Stops the transfer. The phone doesn't get the file any more, unless it has it already.</summary>
    void Cancel();
}

internal sealed class PhoneFileTransfer(string filePath, WatchEvents events, Action cancel) : IPhoneFileTransfer
{
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public event EventHandler? ProgressChanged;

    public string FilePath { get; } = filePath;

    public double? Progress { get; private set; }

    public Task Completion => _completion.Task;

    public void Cancel()
    {
        _completion.TrySetCanceled();
        cancel();
    }

    public void Report(double progress)
    {
        Progress = progress;
        events.Raise(ProgressChanged, this);
    }

    public void Complete()
    {
        _completion.TrySetResult();
    }

    public void Fail(string error)
    {
        _completion.TrySetException(new InvalidOperationException($"The file didn't get to the phone: {error}"));
    }
}
