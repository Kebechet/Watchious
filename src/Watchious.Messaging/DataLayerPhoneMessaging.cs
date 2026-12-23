using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using Watchious.Essentials;

namespace Watchious.Messaging;

// What the Wear OS Data Layer offers, which DataLayerPhoneMessaging builds on: messages to the connected phone,
// and data items that reach it even when it isn't running.
internal interface IDataLayerChannel
{
    Task<bool> IsPhoneConnectedAsync();

    Task<bool> IsPhoneAppInstalledAsync();

    Task SendMessageAsync(string path, byte[] data);

    Task PutDataItemAsync(string path, IReadOnlyDictionary<string, string> values);

    // From every node, as the phone never deletes what it put.
    Task DeleteDataItemAsync(string uri);
}

// Plugin.Maui.WearableMessaging's Data Layer format: messages on "/message" as a UTF-8 JSON object of strings; a
// message that waits for an answer carries "_requestId", and the answer is another "/message" carrying
// "_replyToId" with the same value; the application context is the data item "/application_context" with the JSON
// in "context" and the time in "timestamp"; each user info is a data item of its own, "/userinfo/<time>_<id>", with the
// JSON in "userinfo".
// owner, if any, is disposed with it: on Wear OS the channel, whose listeners must be removed.
internal sealed class DataLayerPhoneMessaging : IPhoneMessaging, IDisposable
{
    public const string MessagePath = "/message";
    public const string ApplicationContextPath = "/application_context";
    public const string UserInfoPathPrefix = "/userinfo/";
    public const string RequestIdKey = "_requestId";
    public const string ReplyToIdKey = "_replyToId";

    private static readonly TimeSpan DefaultReplyTimeout = TimeSpan.FromSeconds(5);
    // Longer than between the two deliveries of the same thing. Not kept for good, since a restarted phone counts its messages
    // from the start again.
    private static readonly TimeSpan SeenTime = TimeSpan.FromMinutes(1);

    private readonly IDataLayerChannel _channel;
    private readonly PhoneInbox _inbox;
    private readonly PhoneOutbox _outbox;
    private readonly WatchEvents _events;
    private readonly IDisposable? _owner;
    private readonly TimeProvider _time;
    private readonly ConcurrentDictionary<string, TaskCompletionSource<IReadOnlyDictionary<string, string>>> _pendingReplies = new();
    private readonly Lock _seenLock = new();
    private readonly Dictionary<string, (long Time, Lazy<Task> Handling)> _seen = [];
    private IReadOnlyDictionary<string, string> _receivedApplicationContext = new Dictionary<string, string>();

    public DataLayerPhoneMessaging(IDataLayerChannel channel, PhoneInbox inbox, WatchEvents events, IDisposable? owner = null, TimeProvider? time = null)
    {
        _channel = channel;
        _inbox = inbox;
        _outbox = new PhoneOutbox(this);
        _events = events;
        _owner = owner;
        _time = time ?? TimeProvider.System;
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

    public event EventHandler<PhoneReachabilityChangedEventArgs>? ReachabilityChanged;

    public IReadOnlyDictionary<string, string> ReceivedApplicationContext => _receivedApplicationContext;

    public Task<bool> IsPhoneReachableAsync()
    {
        return _channel.IsPhoneConnectedAsync();
    }

    public Task<bool> IsCompanionAppInstalledAsync()
    {
        return _channel.IsPhoneAppInstalledAsync();
    }

    public void Dispose()
    {
        _owner?.Dispose();
    }

    public Task SendMessageAsync(IReadOnlyDictionary<string, string> message)
    {
        return _channel.SendMessageAsync(MessagePath, MessageJson.Encode(message));
    }

    public Task SendMessageWhenReachableAsync(IReadOnlyDictionary<string, string> message, CancellationToken cancellationToken)
    {
        return _outbox.SendWhenReachableAsync(message, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, string>> SendMessageWithReplyAsync(
        IReadOnlyDictionary<string, string> message,
        TimeSpan? timeout = null)
    {
        var requestId = Guid.NewGuid().ToString();
        var reply = new TaskCompletionSource<IReadOnlyDictionary<string, string>>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingReplies[requestId] = reply;
        try
        {
            var request = new Dictionary<string, string>(message) { [RequestIdKey] = requestId };
            await _channel.SendMessageAsync(MessagePath, MessageJson.Encode(request));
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

    public Task UpdateApplicationContextAsync(IReadOnlyDictionary<string, string> context)
    {
        var values = new Dictionary<string, string>
        {
            ["context"] = Encoding.UTF8.GetString(MessageJson.Encode(context)),
            ["timestamp"] = Timestamp(),
        };
        return _channel.PutDataItemAsync(ApplicationContextPath, values);
    }

    // The plugin's path: with a new one for each, none replaces one that the phone hasn't got yet.
    public Task TransferUserInfoAsync(IReadOnlyDictionary<string, string> userInfo)
    {
        var id = Guid.NewGuid().ToString("N");
        var timestamp = Timestamp();
        var values = new Dictionary<string, string>
        {
            ["userinfo"] = Encoding.UTF8.GetString(MessageJson.Encode(userInfo)),
            ["timestamp"] = timestamp,
            ["id"] = id,
        };
        return _channel.PutDataItemAsync($"{UserInfoPathPrefix}{timestamp}_{id}", values);
    }

    // From the channel, as OnDataItemAsync: a message the phone sent. Both get everything twice while the app runs, from the
    // app's own listeners and from the service that starts a closed app, and complete when the app has handled it, whichever
    // came first. id is the same for both.
    public Task OnMessageAsync(string id, string path, byte[] data)
    {
        return HandleOnceAsync(id, () => HandleMessageAsync(path, data));
    }

    public Task OnDataItemAsync(string uri, string path, IReadOnlyDictionary<string, string> values)
    {
        if (path == ApplicationContextPath)
        {
            return HandleOnceAsync($"{uri} {values.GetValueOrDefault("timestamp")}", () => HandleApplicationContext(values));
        }

        return path.StartsWith(UserInfoPathPrefix, StringComparison.Ordinal)
            ? HandleOnceAsync(uri, () => HandleUserInfoAsync(uri, values))
            : Task.CompletedTask;
    }

    public void OnReachabilityChanged(bool isReachable)
    {
        _events.Raise(ReachabilityChanged, this, new PhoneReachabilityChangedEventArgs(isReachable));
    }

    private Task HandleOnceAsync(string id, Func<Task> handle)
    {
        Lazy<Task> handling;
        lock (_seenLock)
        {
            foreach (var old in _seen.Where(seen => _time.GetElapsedTime(seen.Value.Time) > SeenTime).Select(seen => seen.Key).ToArray())
            {
                _seen.Remove(old);
            }

            handling = _seen.TryGetValue(id, out var seen) ? seen.Handling : new Lazy<Task>(handle);
            _seen.TryAdd(id, (_time.GetTimestamp(), handling));
        }

        // Outside the lock, as this calls subscribers of the app.
        return handling.Value;
    }

    private Task HandleMessageAsync(string path, byte[] data)
    {
        if (path != MessagePath || data.Length == 0)
        {
            return Task.CompletedTask;
        }

        var message = MessageJson.Decode(data);
        if (message is null)
        {
            return Task.CompletedTask;
        }

        if (message.TryGetValue(ReplyToIdKey, out var replyToId))
        {
            if (_pendingReplies.TryGetValue(replyToId, out var pending))
            {
                pending.TrySetResult(message);
            }

            return Task.CompletedTask;
        }

        Func<IReadOnlyDictionary<string, string>, Task>? reply = null;
        if (message.TryGetValue(RequestIdKey, out var requestId))
        {
            reply = answer => SendMessageAsync(new Dictionary<string, string>(answer) { [ReplyToIdKey] = requestId });
        }

        return _inbox.DeliverMessageAsync(new PhoneMessageReceivedEventArgs(message, reply));
    }

    private Task HandleApplicationContext(IReadOnlyDictionary<string, string> values)
    {
        var context = Decode(values, "context");
        if (context is not null)
        {
            _receivedApplicationContext = context;
            _events.Raise(ApplicationContextChanged, this);
        }

        return Task.CompletedTask;
    }

    // Deleted once it is in the app's own storage: otherwise it would come again at each start of the app.
    private async Task HandleUserInfoAsync(string uri, IReadOnlyDictionary<string, string> values)
    {
        var userInfo = Decode(values, "userinfo");
        if (userInfo is null)
        {
            return;
        }

        var isStored = _inbox.AddUserInfo(uri, userInfo);
        var delivery = _inbox.DeliverUserInfosAsync();
        if (isStored)
        {
            await _events.RunAsync(() => _channel.DeleteDataItemAsync(uri), nameof(IPhoneMessaging));
        }

        await delivery;
    }

    private static Dictionary<string, string>? Decode(IReadOnlyDictionary<string, string> values, string key)
    {
        return values.TryGetValue(key, out var json) ? MessageJson.Decode(Encoding.UTF8.GetBytes(json)) : null;
    }

    private static string Timestamp()
    {
        return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
    }
}
