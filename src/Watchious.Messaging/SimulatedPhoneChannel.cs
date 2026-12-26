using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Messaging;

// The phone of the preview and live mode, behind the same messaging as a Wear OS watch's. It answers as the app's phone.json says, and
// a question that isn't in there with the question itself. What the two only transfer waits, as on the watches, until the phone is in
// reach and has the app.
internal sealed class SimulatedPhoneChannel : IDataLayerChannel, IDisposable
{
    private readonly ISimulatedPhone _phone;
    private readonly ILogger _logger;
    private readonly PhoneScript _script;
    private readonly DataLayerPhoneMessaging _messaging;
    private readonly Lock _lock = new();
    private readonly List<WaitingItem> _waiting = [];
    private bool _isAppInReach;

    private SimulatedPhoneChannel(ISimulatedPhone phone, PhoneInbox inbox, WatchEvents events, ILogger logger)
    {
        _phone = phone;
        _logger = logger;
        _script = ReadScript();
        _messaging = new DataLayerPhoneMessaging(this, inbox, events, this);
        _isAppInReach = IsAppInReach;
    }

    private bool IsAppInReach => _phone.IsReachable && _phone.IsAppInstalled;

    public static DataLayerPhoneMessaging CreateMessaging(ISimulatedPhone phone, PhoneInbox inbox, WatchEvents events, ILogger logger)
    {
        var channel = new SimulatedPhoneChannel(phone, inbox, events, logger);
        phone.Changed += channel.OnPhoneChanged;
        phone.Sending += channel.OnSending;
        // The watch has it from an earlier time, so whether or not the phone is there now.
        if (channel._script.ApplicationContext is not null)
        {
            channel.Arrive(channel.ForWatch(PhoneDelivery.ApplicationContext, channel._script.ApplicationContext));
        }

        // What the app was closed on.
        _ = inbox.DeliverItemsAsync();
        return channel._messaging;
    }

    public void Dispose()
    {
        _phone.Changed -= OnPhoneChanged;
        _phone.Sending -= OnSending;
    }

    public Task<bool> IsPhoneConnectedAsync()
    {
        return Task.FromResult(_phone.IsReachable);
    }

    public Task<bool> IsPhoneAppInstalledAsync()
    {
        return Task.FromResult(_phone.IsAppInstalled);
    }

    public Task SendMessageAsync(string path, byte[] data)
    {
        if (!_phone.IsReachable)
        {
            return Task.FromException(new InvalidOperationException("The phone isn't reachable."));
        }

        var message = MessageJson.Decode(data)!;
        message.Remove(DataLayerPhoneMessaging.RequestIdKey, out var requestId);
        var isAnswer = message.Remove(DataLayerPhoneMessaging.ReplyToIdKey);
        var delivery = isAnswer ? PhoneDelivery.Answer : requestId is null ? PhoneDelivery.Message : PhoneDelivery.Question;
        var text = ToText(message);
        _phone.Show(delivery, text, isFromWatch: true, _phone.IsAppInstalled ? null : "no phone app gets it");
        if (!_phone.IsAppInstalled)
        {
            return Task.CompletedTask;
        }

        _phone.Receive(delivery, text);
        var reply = isAnswer ? null : FindReply(message, text, isQuestion: requestId is not null);
        if (reply is not null)
        {
            SendToWatch(requestId is null ? PhoneDelivery.Message : PhoneDelivery.Answer, reply, requestId);
        }

        return Task.CompletedTask;
    }

    public Task PutDataItemAsync(string path, IReadOnlyDictionary<string, string> values)
    {
        var isContext = path == DataLayerPhoneMessaging.ApplicationContextPath;
        var text = values[isContext ? "context" : "userinfo"];
        TransferToPhone(path, isContext ? PhoneDelivery.ApplicationContext : PhoneDelivery.UserInfo, text);
        return Task.CompletedTask;
    }

    public Task PutFileAsync(string path, IReadOnlyDictionary<string, string> values, string filePath)
    {
        var size = new FileInfo(filePath).Length;
        TransferToPhone(path, PhoneDelivery.File, values.GetValueOrDefault("metadata", "{}"), $"{values["filename"]}, {size} bytes");
        return Task.CompletedTask;
    }

    public Task DeleteDataItemAsync(string uri, string? timestamp)
    {
        lock (_lock)
        {
            _waiting.RemoveAll(item => item.IsFromWatch && $"wear:{item.Path}" == uri);
        }

        return Task.CompletedTask;
    }

    public Task SaveFileAsync(string uri, string filePath)
    {
        return Task.FromException(new NotSupportedException("The simulated phone sends no files."));
    }

    private static string ToText(IReadOnlyDictionary<string, string> values)
    {
        return Encoding.UTF8.GetString(MessageJson.Encode(values));
    }

    private Dictionary<string, string>? FindReply(Dictionary<string, string> message, string text, bool isQuestion)
    {
        if (_phone.FindReply is null)
        {
            return _script.FindReply(message) ?? (isQuestion ? message : null);
        }

        var reply = _phone.FindReply(text);
        return reply is null ? null : MessageJson.Decode(Encoding.UTF8.GetBytes(reply));
    }

    private PhoneScript ReadScript()
    {
        try
        {
            var json = _phone.ReadScript();
            return json is null ? PhoneScript.Empty : PhoneScript.Parse(json);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or FormatException)
        {
            _logger.LogWarning("Simulation/phone.json can't be read, so the phone only repeats questions: {Problem}", exception.Message);
            return PhoneScript.Empty;
        }
    }

    // What the user sends on the page.
    private void OnSending(PhoneDelivery delivery, string text)
    {
        var values = MessageJson.Decode(Encoding.UTF8.GetBytes(text));
        if (values is null)
        {
            _phone.Show(delivery, text, isFromWatch: false, "not sent, as it isn't a JSON object");
            return;
        }

        if (delivery is PhoneDelivery.ApplicationContext or PhoneDelivery.UserInfo)
        {
            Transfer(ForWatch(delivery, values));
        }
        else if (IsAppInReach)
        {
            SendToWatch(delivery, values, null);
        }
        else
        {
            _phone.Show(delivery, text, isFromWatch: false, "not sent, as the watch is out of reach");
        }
    }

    private void OnPhoneChanged()
    {
        WaitingItem[] arriving;
        bool isAppInReach;
        lock (_lock)
        {
            isAppInReach = IsAppInReach;
            if (isAppInReach == _isAppInReach)
            {
                return;
            }

            _isAppInReach = isAppInReach;
            arriving = isAppInReach ? [.. _waiting] : [];
            _waiting.RemoveAll(arriving.Contains);
        }

        _messaging.OnReachabilityChanged(isAppInReach);
        foreach (var item in arriving)
        {
            Arrive(item);
        }
    }

    private void TransferToPhone(string path, PhoneDelivery delivery, string values, string? note = null)
    {
        Transfer(new WaitingItem(path, delivery, values, IsFromWatch: true, note, () => { }));
    }

    private void Transfer(WaitingItem item)
    {
        bool isAppInReach;
        lock (_lock)
        {
            isAppInReach = _isAppInReach;
            if (!isAppInReach)
            {
                // As the Data Layer and WatchConnectivity: of the application context only the latest one counts.
                _waiting.RemoveAll(other => other.Path == item.Path && other.IsFromWatch == item.IsFromWatch);
                _waiting.Add(item);
            }
        }

        if (isAppInReach)
        {
            Arrive(item);
            return;
        }

        var note = item.IsFromWatch ? "waits for the phone" : "waits for the watch";
        _phone.Show(item.Delivery, item.Values, item.IsFromWatch, item.Note is null ? note : $"{item.Note}, {note}");
    }

    private void Arrive(WaitingItem item)
    {
        _phone.Show(item.Delivery, item.Values, item.IsFromWatch, item.Note);
        if (item.IsFromWatch)
        {
            _phone.Receive(item.Delivery, item.Values);
        }

        item.Deliver();
    }

    private WaitingItem ForWatch(PhoneDelivery delivery, Dictionary<string, string> values)
    {
        var isContext = delivery == PhoneDelivery.ApplicationContext;
        var id = Guid.NewGuid().ToString("N");
        var path = isContext ? DataLayerPhoneMessaging.ApplicationContextPath : DataLayerPhoneMessaging.UserInfoPathPrefix + id;
        var text = ToText(values);
        // Two within a millisecond are still two, hence no time.
        var item = new Dictionary<string, string> { [isContext ? "context" : "userinfo"] = text, ["timestamp"] = id };
        return new WaitingItem(path, delivery, text, IsFromWatch: false, null, () => _ = _messaging.OnDataItemAsync($"wear://phone{path}", path, item));
    }

    private void SendToWatch(PhoneDelivery delivery, Dictionary<string, string> values, string? replyToId)
    {
        var message = new Dictionary<string, string>(values);
        if (delivery == PhoneDelivery.Question)
        {
            message[DataLayerPhoneMessaging.RequestIdKey] = Guid.NewGuid().ToString();
        }

        if (replyToId is not null)
        {
            message[DataLayerPhoneMessaging.ReplyToIdKey] = replyToId;
        }

        _phone.Show(delivery, ToText(values), isFromWatch: false);
        // On a background thread, as from a real phone, and after the call that it answers.
        _ = Task.Run(() => _messaging.OnMessageAsync(Guid.NewGuid().ToString(), DataLayerPhoneMessaging.MessagePath, MessageJson.Encode(message)));
    }

    private sealed record WaitingItem(string Path, PhoneDelivery Delivery, string Values, bool IsFromWatch, string? Note, Action Deliver);
}
