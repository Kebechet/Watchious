using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace Watchious.Authentication;

// Sign in with Apple through the SwiftUI host (watchOS/Authentication.swift).
internal sealed partial class AppleAccount : IAppleAccount
{
    private static readonly ConcurrentDictionary<long, TaskCompletionSource<string>> Questions = new();
    private static long _lastToken;
    // Static, as the native callback is.
    private static Action? _onRevoked;

    public unsafe void Start(Action onRevoked)
    {
        _onRevoked = onRevoked;
        Start(&OnAnswer);
    }

    public async Task<AppleSignInResult> SignInAsync(AppleSignInOptions options)
    {
        var answer = await AskAsync(token => SignIn(
            options.IncludeFullNameScope ? 1 : 0,
            options.IncludeEmailScope ? 1 : 0,
            options.Nonce ?? "",
            options.State ?? "",
            token));
        return answer.GetAccount();
    }

    public async Task<AppleCredentialState> GetStateAsync(string userId)
    {
        var answer = await AskAsync(token => ReadState(userId, token));
        return answer.CredentialState;
    }

    private static async Task<AppleAccountAnswer> AskAsync(Action<long> ask)
    {
        var token = Interlocked.Increment(ref _lastToken);
        var question = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        Questions[token] = question;
        ask(token);
        var json = await question.Task;
        return AppleAccountAnswer.Read(json);
    }

    // The native callback must not let exceptions escape into Swift.
    [UnmanagedCallersOnly]
    private static unsafe void OnAnswer(long token, byte* json)
    {
        if (token == 0)
        {
            // AppleSignInAuthenticator raises its event through WatchEvents, which catches what the app's handlers throw.
            _onRevoked?.Invoke();
            return;
        }

        if (Questions.TryRemove(token, out var question))
        {
            question.TrySetResult(Marshal.PtrToStringUTF8((nint)json) ?? "");
        }
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_apple_sign_in_listen")]
    private static unsafe partial void Start(delegate* unmanaged<long, byte*, void> onAnswer);

    [LibraryImport("__Internal", EntryPoint = "watchious_apple_sign_in_start", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void SignIn(int wantsName, int wantsEmail, string nonce, string state, long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_apple_sign_in_state", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void ReadState(string userId, long token);
}
