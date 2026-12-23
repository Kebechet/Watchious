using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Watchious.Push;

// Apple's push service through the SwiftUI host (watchOS/Push.swift, which Watchious.Sdk compiles into the host).
internal sealed partial class ApplePushNotifications : IPushNotifications
{
    // The native callbacks are static by nature; the service is a singleton.
    private static ApplePushNotifications? _current;

    private readonly PushReceiver _receiver;
    // Everyone who waits for the token shares this until it comes, so that one that gives up doesn't take it from the others.
    private TaskCompletionSource<string>? _registration;

    public unsafe ApplePushNotifications(PushReceiver receiver)
    {
        _receiver = receiver;
        _current = this;
        SetCallbacks(&OnToken, &OnReceived);
    }

    public event EventHandler<PushTokenChangedEventArgs>? TokenChanged
    {
        add => _receiver.TokenChanged += value;
        remove => _receiver.TokenChanged -= value;
    }

    public event EventHandler<PushReceivedEventArgs>? NotificationReceived
    {
        add => _receiver.NotificationReceived += value;
        remove => _receiver.NotificationReceived -= value;
    }

    public bool IsSupported => true;

    public async Task<string> RegisterAsync(CancellationToken cancellationToken)
    {
        var registration = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        registration = Interlocked.CompareExchange(ref _registration, registration, null) ?? registration;
        Register();
        return await registration.Task.WaitAsync(cancellationToken);
    }

    public Task UnregisterAsync()
    {
        Unregister();
        _receiver.ForgetToken();
        return Task.CompletedTask;
    }

    private void HandleToken(string? token, string? error)
    {
        var registration = Interlocked.Exchange(ref _registration, null);
        if (token is null)
        {
            registration?.TrySetException(new InvalidOperationException($"Apple's push service gave no token: {error}"));
            return;
        }

        registration?.TrySetResult(token);
        _ = Task.Run(() => _receiver.HandleTokenAsync(token));
    }

    // watchOS may suspend the app once the host knows that the work is done, so that comes last, whatever happens.
    private async Task HandleAsync(long token, string json)
    {
        try
        {
            var message = JsonSerializer.Deserialize(json, PushJsonContext.Default.PushMessage)!;
            await _receiver.HandleAsync(message);
        }
        finally
        {
            WorkDone(token);
        }
    }

    [UnmanagedCallersOnly]
    private static unsafe void OnToken(byte* tokenUtf8, byte* errorUtf8)
    {
        _current?.HandleToken(Marshal.PtrToStringUTF8((nint)tokenUtf8), Marshal.PtrToStringUTF8((nint)errorUtf8));
    }

    [UnmanagedCallersOnly]
    private static unsafe void OnReceived(long token, byte* jsonUtf8)
    {
        var json = Marshal.PtrToStringUTF8((nint)jsonUtf8)!;
        Task.Run(() => _current!.HandleAsync(token, json));
    }

    // The token or the error, and a push (a token for WorkDone, and a PushMessage as JSON).
    [LibraryImport("__Internal", EntryPoint = "watchious_push_set_callbacks")]
    private static unsafe partial void SetCallbacks(delegate* unmanaged<byte*, byte*, void> token, delegate* unmanaged<long, byte*, void> received);

    [LibraryImport("__Internal", EntryPoint = "watchious_push_register")]
    private static partial void Register();

    [LibraryImport("__Internal", EntryPoint = "watchious_push_unregister")]
    private static partial void Unregister();

    // platforms/watchOS/Host/PendingWork.swift
    [LibraryImport("__Internal", EntryPoint = "watchious_work_done")]
    private static partial void WorkDone(long token);
}

// Source-generated, so it works under NativeAOT on the watch.
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(PushMessage))]
internal sealed partial class PushJsonContext : JsonSerializerContext;
