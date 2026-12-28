using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace Watchious.AppIntents;

// watchOS runs the app's intents through the SwiftUI host (watchOS/AppIntents.swift).
internal sealed partial class AppleAppIntents : IAppIntentSystem
{
    private static readonly ConcurrentDictionary<long, CancellationTokenSource> Running = new();
    private static readonly ConcurrentDictionary<long, TaskCompletionSource<string?>> NextActions = new();
    private static long _lastNextAction;
    // Static, as the native callback is.
    private static Func<string, CancellationToken, Task<AppIntentAnswer>>? _perform;

    public unsafe void Start(Func<string, CancellationToken, Task<AppIntentAnswer>> perform)
    {
        _perform = perform;
        Listen(&OnRequest);
    }

    public unsafe Task<string?> SetNextActionAsync(string id)
    {
        var token = Interlocked.Increment(ref _lastNextAction);
        var answer = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        NextActions[token] = answer;
        SetNextAction(id, token, &OnNextActionSet);
        return answer.Task;
    }

    [UnmanagedCallersOnly]
    private static unsafe void OnNextActionSet(long token, byte* error)
    {
        if (NextActions.TryRemove(token, out var answer))
        {
            answer.SetResult(Marshal.PtrToStringUTF8((nint)error));
        }
    }

    // Without an id, the watch doesn't wait for that one any more. The native callback must not let exceptions escape into Swift.
    [UnmanagedCallersOnly]
    private static unsafe void OnRequest(long token, byte* id)
    {
        if (id is null)
        {
            if (Running.TryGetValue(token, out var running))
            {
                running.Cancel();
            }

            return;
        }

        var cancellation = new CancellationTokenSource();
        Running[token] = cancellation;
        _ = PerformAsync(token, Marshal.PtrToStringUTF8((nint)id) ?? "", cancellation.Token);
    }

    private static async Task PerformAsync(long token, string id, CancellationToken cancellationToken)
    {
        var answer = await _perform!(id, cancellationToken);
        Running.TryRemove(token, out _);
        Answer(token, answer.ToJson());
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_app_intents_listen")]
    private static unsafe partial void Listen(delegate* unmanaged<long, byte*, void> onRequest);

    [LibraryImport("__Internal", EntryPoint = "watchious_app_intents_answer", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void Answer(long token, string json);

    [LibraryImport("__Internal", EntryPoint = "watchious_action_button_set_next", StringMarshalling = StringMarshalling.Utf8)]
    private static unsafe partial void SetNextAction(string id, long token, delegate* unmanaged<long, byte*, void> onSet);
}
