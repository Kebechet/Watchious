using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Messaging;

// WatchConnectivity through the SwiftUI host (watchOS/WatchConnectivity.swift, which Watchious.Sdk compiles into the
// host). WCSession's property-list dictionaries cross the C boundary as JSON objects of strings; answers to a
// message use WatchConnectivity's own reply handler, as the plugin does on the iPhone.
internal sealed partial class WatchConnectivityPhoneMessaging : IPhoneMessaging, IDisposable
{
    private static readonly TimeSpan DefaultReplyTimeout = TimeSpan.FromSeconds(5);

    // The registered instance, which the native callbacks (static by nature) reach. The service is a singleton.
    private static WatchConnectivityPhoneMessaging? _current;

    private readonly ConcurrentDictionary<long, TaskCompletionSource<IReadOnlyDictionary<string, string>>> _pendingReplies = new();
    private readonly ConcurrentDictionary<long, PhoneFileTransfer> _fileTransfers = new();
    private readonly TaskCompletionSource _activation = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly PhoneInbox _inbox;
    private readonly PhoneOutbox _outbox;
    private readonly WatchEvents _events;
    private readonly ILogger _logger;
    private long _lastRequestId;
    private long _lastFileTransferId;
    private IReadOnlyDictionary<string, string> _receivedApplicationContext = new Dictionary<string, string>();

    public unsafe WatchConnectivityPhoneMessaging(PhoneInbox inbox, WatchEvents events, ILogger<WatchConnectivityPhoneMessaging> logger)
    {
        _inbox = inbox;
        _outbox = new PhoneOutbox(this);
        _events = events;
        _logger = logger;
        _current = this;
        SetFileCallbacks(&OnFile, &OnFileProgress, &OnFileFinished);
        Start(&OnActivated, &OnMessage, &OnReply, &OnApplicationContext, &OnUserInfo, &OnReachability);
        // What the app was closed on.
        _ = _inbox.DeliverItemsAsync();
    }

    public event EventHandler<PhoneMessageReceivedEventArgs>? MessageReceived
    {
        add => _inbox.MessageReceived += value;
        remove => _inbox.MessageReceived -= value;
    }

    public event EventHandler? ApplicationContextChanged;

    public event EventHandler<PhoneUserInfoReceivedEventArgs>? UserInfoReceived
    {
        add => _inbox.UserInfoReceived += value;
        remove => _inbox.UserInfoReceived -= value;
    }

    public event EventHandler<PhoneFileReceivedEventArgs>? FileReceived
    {
        add => _inbox.FileReceived += value;
        remove => _inbox.FileReceived -= value;
    }

    public event EventHandler<PhoneReachabilityChangedEventArgs>? ReachabilityChanged;

    public IReadOnlyDictionary<string, string> ReceivedApplicationContext => _receivedApplicationContext;

    public Task<bool> IsPhoneReachableAsync()
    {
        return Task.FromResult(IsReachable() != 0);
    }

    public async Task<bool> IsCompanionAppInstalledAsync()
    {
        await _activation.Task;
        return IsCompanionInstalled() != 0;
    }

    public Task SendMessageAsync(IReadOnlyDictionary<string, string> message)
    {
        if (Send(Encoding.UTF8.GetString(MessageJson.Encode(message)), requestId: 0) != 0)
        {
            return Task.FromException(new InvalidOperationException("The phone isn't reachable: WatchConnectivity sends messages only while the phone app can receive them."));
        }

        return Task.CompletedTask;
    }

    public Task SendMessageWhenReachableAsync(IReadOnlyDictionary<string, string> message, CancellationToken cancellationToken)
    {
        return _outbox.SendWhenReachableAsync(message, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, string>> SendMessageWithReplyAsync(
        IReadOnlyDictionary<string, string> message,
        TimeSpan? timeout = null)
    {
        var requestId = Interlocked.Increment(ref _lastRequestId);
        var reply = new TaskCompletionSource<IReadOnlyDictionary<string, string>>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingReplies[requestId] = reply;
        try
        {
            if (Send(Encoding.UTF8.GetString(MessageJson.Encode(message)), requestId) != 0)
            {
                throw new InvalidOperationException("The phone isn't reachable: WatchConnectivity sends messages only while the phone app can receive them.");
            }

            return await reply.Task.WaitAsync(timeout ?? DefaultReplyTimeout);
        }
        catch (TimeoutException)
        {
            throw new TimeoutException($"The phone didn't answer within {(timeout ?? DefaultReplyTimeout).TotalSeconds} seconds.");
        }
        finally
        {
            _pendingReplies.TryRemove(requestId, out _);
        }
    }

    public async Task UpdateApplicationContextAsync(IReadOnlyDictionary<string, string> context)
    {
        await _activation.Task;
        if (UpdateApplicationContext(Encoding.UTF8.GetString(MessageJson.Encode(context))) != 0)
        {
            throw new InvalidOperationException("WatchConnectivity didn't take the application context; the log has its reason.");
        }
    }

    public async Task TransferUserInfoAsync(IReadOnlyDictionary<string, string> userInfo)
    {
        await _activation.Task;
        TransferUserInfo(Encoding.UTF8.GetString(MessageJson.Encode(userInfo)));
    }

    public async Task<IPhoneFileTransfer> TransferFileAsync(string filePath, IReadOnlyDictionary<string, string>? metadata)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("There is no such file to transfer.", filePath);
        }

        await _activation.Task;
        var id = Interlocked.Increment(ref _lastFileTransferId);
        var transfer = new PhoneFileTransfer(filePath, _events, () =>
        {
            _fileTransfers.TryRemove(id, out _);
            CancelFile(id);
        });
        _fileTransfers[id] = transfer;
        TransferFile(id, filePath, metadata is null ? null : Encoding.UTF8.GetString(MessageJson.Encode(metadata)));
        return transfer;
    }

    public void Dispose()
    {
        Interlocked.CompareExchange(ref _current, null, this);
    }

    // watchOS may suspend the app once the host knows that what came is handled, so that comes last, whatever happens.
    private static async Task ReportHandledAsync(Task handling, long token)
    {
        try
        {
            await handling;
        }
        finally
        {
            Handled(token);
        }
    }

    // The native callbacks must not let exceptions escape into Swift. error is null when the session is active.
    [UnmanagedCallersOnly]
    private static unsafe void OnActivated(byte* error)
    {
        if (error is null)
        {
            _current?._activation.TrySetResult();
        }
        else
        {
            _current?._activation.TrySetException(new InvalidOperationException($"WatchConnectivity didn't start: {Marshal.PtrToStringUTF8((nint)error)}"));
        }
    }

    // WatchConnectivity gives it only once, so it is stored before this returns.
    [UnmanagedCallersOnly]
    private static unsafe void OnUserInfo(long token, byte* json)
    {
        try
        {
            var current = _current!;
            var userInfo = MessageJson.Decode(new ReadOnlySpan<byte>(json, NativeLength(json)));
            if (userInfo is not null)
            {
                current._inbox.AddUserInfo(Guid.NewGuid().ToString("N"), userInfo);
            }

            _ = ReportHandledAsync(current._inbox.DeliverItemsAsync(), token);
        }
        catch (Exception exception)
        {
            _current?._logger.LogError(exception, "A WatchConnectivity callback threw.");
            Handled(token);
        }
    }

    // watchOS deletes the file once this returns.
    [UnmanagedCallersOnly]
    private static unsafe void OnFile(long token, byte* path, byte* metadataJson)
    {
        try
        {
            var current = _current!;
            var receivedPath = Marshal.PtrToStringUTF8((nint)path)!;
            var ownPath = current._inbox.CreateFilePath(Path.GetFileName(receivedPath));
            File.Move(receivedPath, ownPath);
            var metadata = MessageJson.Decode(new ReadOnlySpan<byte>(metadataJson, NativeLength(metadataJson))) ?? [];
            current._inbox.AddFile(Guid.NewGuid().ToString("N"), ownPath, metadata);
            _ = ReportHandledAsync(current._inbox.DeliverItemsAsync(), token);
        }
        catch (Exception exception)
        {
            _current?._logger.LogError(exception, "A file from the phone got lost.");
            Handled(token);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnFileProgress(long id, double progress)
    {
        if (_current is not null && _current._fileTransfers.TryGetValue(id, out var transfer))
        {
            transfer.Report(progress);
        }
    }

    // error is null when the phone has the file.
    [UnmanagedCallersOnly]
    private static unsafe void OnFileFinished(long id, byte* error)
    {
        if (_current is null || !_current._fileTransfers.TryRemove(id, out var transfer))
        {
            return;
        }

        if (error is null)
        {
            transfer.Complete();
        }
        else
        {
            transfer.Fail(Marshal.PtrToStringUTF8((nint)error)!);
        }
    }

    [UnmanagedCallersOnly]
    private static void OnReachability(int isReachable)
    {
        var current = _current;
        current?._events.Raise(current.ReachabilityChanged, current, new PhoneReachabilityChangedEventArgs(isReachable != 0), nameof(ReachabilityChanged));
    }

    [UnmanagedCallersOnly]
    private static unsafe void OnMessage(long replyToken, byte* json)
    {
        try
        {
            var current = _current;
            var message = MessageJson.Decode(new ReadOnlySpan<byte>(json, NativeLength(json)));
            if (current is null || message is null)
            {
                return;
            }

            Func<IReadOnlyDictionary<string, string>, Task>? reply = null;
            if (replyToken != 0)
            {
                reply = answer =>
                {
                    Reply(replyToken, Encoding.UTF8.GetString(MessageJson.Encode(answer)));
                    return Task.CompletedTask;
                };
            }

            _ = current._inbox.DeliverMessageAsync(new PhoneMessageReceivedEventArgs(message, reply));
        }
        catch (Exception exception)
        {
            _current?._logger.LogError(exception, "A WatchConnectivity callback threw.");
        }
    }

    [UnmanagedCallersOnly]
    private static unsafe void OnReply(long requestId, byte* json, byte* error)
    {
        try
        {
            var current = _current;
            if (current is null || !current._pendingReplies.TryRemove(requestId, out var reply))
            {
                return;
            }

            if (error is not null)
            {
                reply.TrySetException(new InvalidOperationException(Marshal.PtrToStringUTF8((nint)error)));
                return;
            }

            var message = MessageJson.Decode(new ReadOnlySpan<byte>(json, NativeLength(json)));
            reply.TrySetResult(message ?? new Dictionary<string, string>());
        }
        catch (Exception exception)
        {
            _current?._logger.LogError(exception, "A WatchConnectivity callback threw.");
        }
    }

    [UnmanagedCallersOnly]
    private static unsafe void OnApplicationContext(long token, byte* json)
    {
        try
        {
            var current = _current!;
            var context = MessageJson.Decode(new ReadOnlySpan<byte>(json, NativeLength(json)));
            if (context is null)
            {
                Handled(token);
                return;
            }

            current._receivedApplicationContext = context;
            var delivery = current._inbox.DeliverContextAsync(
                context,
                () => current._events.Raise(current.ApplicationContextChanged, current, nameof(ApplicationContextChanged)));
            _ = ReportHandledAsync(delivery, token);
        }
        catch (Exception exception)
        {
            _current?._logger.LogError(exception, "A WatchConnectivity callback threw.");
            Handled(token);
        }
    }

    private static unsafe int NativeLength(byte* text)
    {
        return text is null ? 0 : MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text).Length;
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_messaging_start")]
    private static unsafe partial void Start(
        delegate* unmanaged<byte*, void> onActivated,
        delegate* unmanaged<long, byte*, void> onMessage,
        delegate* unmanaged<long, byte*, byte*, void> onReply,
        delegate* unmanaged<long, byte*, void> onApplicationContext,
        delegate* unmanaged<long, byte*, void> onUserInfo,
        delegate* unmanaged<int, void> onReachability);

    [LibraryImport("__Internal", EntryPoint = "watchious_messaging_is_reachable")]
    private static partial int IsReachable();

    [LibraryImport("__Internal", EntryPoint = "watchious_messaging_is_companion_installed")]
    private static partial int IsCompanionInstalled();

    // requestId 0 sends without waiting for an answer. Returns 0 when WatchConnectivity took the message.
    [LibraryImport("__Internal", EntryPoint = "watchious_messaging_send", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int Send(string json, long requestId);

    [LibraryImport("__Internal", EntryPoint = "watchious_messaging_reply", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void Reply(long replyToken, string json);

    [LibraryImport("__Internal", EntryPoint = "watchious_messaging_update_context", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int UpdateApplicationContext(string json);

    [LibraryImport("__Internal", EntryPoint = "watchious_messaging_transfer_user_info", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void TransferUserInfo(string json);

    // The token of a user info, a file or an application context.
    [LibraryImport("__Internal", EntryPoint = "watchious_messaging_handled")]
    private static partial void Handled(long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_messaging_set_file_callbacks")]
    private static unsafe partial void SetFileCallbacks(
        delegate* unmanaged<long, byte*, byte*, void> onFile,
        delegate* unmanaged<long, double, void> onProgress,
        delegate* unmanaged<long, byte*, void> onFinished);

    [LibraryImport("__Internal", EntryPoint = "watchious_messaging_transfer_file", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void TransferFile(long id, string path, string? metadataJson);

    [LibraryImport("__Internal", EntryPoint = "watchious_messaging_cancel_file")]
    private static partial void CancelFile(long id);
}
