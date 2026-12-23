using Watchious.Essentials;

namespace Watchious.Messaging;

// A file on its way to the phone. It goes on when the app is closed.
public interface IPhoneFileTransfer
{
    // Keep the file there until Completion.
    string FilePath { get; }

    // From 0 to 1. Null on Wear OS, which doesn't tell.
    double? Progress { get; }

    // Raised on any thread.
    event EventHandler? ProgressChanged;

    // watchOS: completes when the phone has the file. Wear OS: when the Data Layer has it, which takes it to the phone and
    // doesn't tell when. Fails when the platform couldn't send it, and is cancelled by Cancel.
    Task Completion { get; }

    // The phone doesn't get the file any more, unless it has it already.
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
