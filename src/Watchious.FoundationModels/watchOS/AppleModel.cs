using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Channels;

namespace Watchious.FoundationModels;

// The Foundation Models framework through the SwiftUI host (watchOS/FoundationModels.swift).
internal sealed partial class AppleModel : IModelBackend
{
    // Static, as the native callback is. The number of each question is its key.
    private static readonly ConcurrentDictionary<long, ChannelWriter<AppleModelMessage>> Questions = new();
    private static long _lastQuestion;

    private readonly Action<string, long> _ask;

    public AppleModel()
        : this(Ask)
    {
    }

    // For the device tests, which ask a model of their own.
    internal unsafe AppleModel(Action<string, long> ask)
    {
        _ask = ask;
        SetCallback(&OnMessage);
    }

    // The numbers are in FoundationModels.swift too.
    public PrivateCloudComputeStatus Status => ReadStatus() switch
    {
        0 => PrivateCloudComputeStatus.Available,
        1 => PrivateCloudComputeStatus.DeviceNotEligible,
        _ => PrivateCloudComputeStatus.NotReady,
    };

    public PrivateCloudComputeQuota GetQuota()
    {
        var state = ReadQuota(out var resetsAt, out var canBeRaised);
        return new PrivateCloudComputeQuota
        {
            IsApproachingLimit = state == 1,
            IsLimitReached = state == 2,
            ResetsAt = resetsAt < 0 ? null : AppleModelMessage.ReadTime(resetsAt),
            CanBeRaised = canBeRaised != 0,
        };
    }

    public void ShowQuotaOptions()
    {
        ShowOptions();
    }

    public async IAsyncEnumerable<ModelAnswer> AskAsync(ModelRequest request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var question = Interlocked.Increment(ref _lastQuestion);
        var messages = Channel.CreateUnbounded<AppleModelMessage>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = true });
        Questions[question] = messages.Writer;
        var text = "";
        try
        {
            _ask(AppleModelMessages.Write(request), question);
            await foreach (var message in messages.Reader.ReadAllAsync(cancellationToken))
            {
                var exception = message.CreateException();
                if (exception is not null)
                {
                    throw exception;
                }

                text = message.Text ?? text;
                yield return new ModelAnswer(text)
                {
                    Usage = message.Usage, Calls = message.Calls, Thoughts = message.Thoughts, IsRefused = message.IsRefused,
                };
            }
        }
        finally
        {
            // Nobody waits for the rest any more.
            if (Questions.TryRemove(question, out _))
            {
                Cancel(question);
            }
        }
    }

    // The native callback must not let exceptions escape into Swift.
    [UnmanagedCallersOnly]
    private static unsafe void OnMessage(long question, byte* json)
    {
        if (!Questions.TryGetValue(question, out var messages))
        {
            return;
        }

        try
        {
            var message = AppleModelMessages.Read(Marshal.PtrToStringUTF8((nint)json) ?? "");
            messages.TryWrite(message);
            if (message.IsEnd && Questions.TryRemove(question, out _))
            {
                messages.TryComplete();
            }
        }
        catch (Exception exception)
        {
            messages.TryComplete(exception);
        }
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_model_set_callback")]
    private static unsafe partial void SetCallback(delegate* unmanaged<long, byte*, void> onMessage);

    [LibraryImport("__Internal", EntryPoint = "watchious_model_status")]
    private static partial int ReadStatus();

    [LibraryImport("__Internal", EntryPoint = "watchious_model_quota")]
    private static partial int ReadQuota(out double resetsAt, out int canBeRaised);

    [LibraryImport("__Internal", EntryPoint = "watchious_model_show_quota_options")]
    private static partial void ShowOptions();

    [LibraryImport("__Internal", EntryPoint = "watchious_model_ask", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void Ask(string request, long question);

    [LibraryImport("__Internal", EntryPoint = "watchious_model_cancel")]
    private static partial void Cancel(long question);
}
