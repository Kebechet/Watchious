using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace Watchious.AppIntents;

// watchOS runs the app's intents through the SwiftUI host (watchOS/AppIntents.swift).
internal sealed partial class AppleAppIntents : IAppIntentSystem
{
    private static readonly ConcurrentDictionary<long, CancellationTokenSource> Running = new();
    // Static, as the native callback is.
    private static Func<string, CancellationToken, Task<AppIntentAnswer>>? _perform;

    public unsafe void Start(Func<string, CancellationToken, Task<AppIntentAnswer>> perform)
    {
        _perform = perform;
        Listen(&OnRequest);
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
}
