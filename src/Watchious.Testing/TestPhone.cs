using System.Text.Json;
using Watchious.Essentials;
using Watchious.Preview;

namespace Watchious.Testing;

public enum PhoneMessageKind
{
    Message,
    // A message that waits for an Answer (IPhoneMessaging.SendMessageWithReplyAsync).
    Question,
    Answer,
    ApplicationContext,
    UserInfo,
    // Its Values are the metadata.
    File,
}

public sealed record PhoneMessage(PhoneMessageKind Kind, IReadOnlyDictionary<string, string> Values);

// The phone with its app, for an app with Kebechet.Watchious.Messaging. TestDevice says whether it is in reach.
public sealed class TestPhone
{
    private readonly Lock _lock = new();
    private readonly List<PhoneMessage> _received = [];
    private readonly SimulatedPhone _phone;
    private readonly Action<Action> _run;

    internal TestPhone(SimulatedPhone phone, Action<Action> run)
    {
        _phone = phone;
        _run = run;
        phone.Received += OnReceived;
    }

    // What the watch app sent and the phone has, the oldest first.
    public IReadOnlyList<PhoneMessage> Received
    {
        get
        {
            lock (_lock)
            {
                return [.. _received];
            }
        }
    }

    // The phone app's answer to a question, or its reply to a message. Null for none, on which a question waits in vain. Until a test
    // sets it, the app's Simulation/phone.json answers, and else a question gets its own values back.
    public Func<IReadOnlyDictionary<string, string>, IReadOnlyDictionary<string, string>?>? Answer
    {
        set => _phone.FindReply = value is null ? null : text =>
        {
            var reply = value(Read(text));
            return reply is null ? null : JsonSerializer.Serialize(reply);
        };
    }

    // From the phone app to the watch app: a Message, a Question, whose Answer shows up in Received, the ApplicationContext or a UserInfo.
    // The watch app gets it on another thread, as on a watch. While the two are out of reach, only the last two arrive, and later.
    public void Send(PhoneMessageKind kind, IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (kind is PhoneMessageKind.Answer or PhoneMessageKind.File)
        {
            throw new ArgumentException($"The simulated phone doesn't send a {kind}.", nameof(kind));
        }

        _run(() => _phone.Send(Enum.Parse<PhoneDelivery>(kind.ToString()), JsonSerializer.Serialize(values)));
    }

    internal void Disconnect()
    {
        _phone.Received -= OnReceived;
    }

    private static Dictionary<string, string> Read(string json)
    {
        return JsonSerializer.Deserialize<Dictionary<string, string>>(json)!;
    }

    private void OnReceived(PhoneDelivery delivery, string values)
    {
        var message = new PhoneMessage(Enum.Parse<PhoneMessageKind>(delivery.ToString()), Read(values));
        lock (_lock)
        {
            _received.Add(message);
        }
    }
}
