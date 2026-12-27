using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Watchious.Essentials;

namespace Watchious.Health;

// The calls of the SwiftUI host whose answer is JSON (watchOS/HealthAnswers.swift): each gets a token, which its answer comes back with.
internal static partial class HealthKitAnswers
{
    private static readonly ConcurrentDictionary<long, TaskCompletionSource<string>> Pending = new();
    private static long _lastToken;

    static unsafe HealthKitAnswers()
    {
        SetCallback(&OnAnswer);
    }

    // Throws PermissionException when the user hasn't allowed it, and HealthKitException for any other error.
    public static Task<string> AskAsync(Action<long> ask)
    {
        var token = Interlocked.Increment(ref _lastToken);
        var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        Pending[token] = completion;
        ask(token);
        return completion.Task;
    }

    // Exceptions must not escape into Swift.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void OnAnswer(long token, int error, byte* text)
    {
        if (!Pending.TryRemove(token, out var completion))
        {
            return;
        }

        var answer = Marshal.PtrToStringUTF8((nint)text) ?? "";
        if (error == 0)
        {
            completion.TrySetResult(answer);
            return;
        }

        var exception = new HealthKitException(error, answer);
        completion.TrySetException(exception.IsPermissionMissing
            ? new PermissionException($"The user hasn't allowed it, or wasn't asked. Ask with IHealthService.RequestPermissions. HealthKit: {answer}")
            : exception);
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_health_set_answer_callback")]
    private static unsafe partial void SetCallback(delegate* unmanaged[Cdecl]<long, int, byte*, void> onAnswer);
}
