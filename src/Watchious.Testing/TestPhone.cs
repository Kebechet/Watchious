using System.Text.Json;
using Watchious.Essentials;
using Watchious.Preview;

namespace Watchious.Testing;

/// <summary>How the watch app and the phone app sent something to each other.</summary>
public enum PhoneMessageKind
{
    /// <summary>A message (IPhoneMessaging.SendMessageAsync).</summary>
    Message,

    /// <summary>A message that waits for an Answer (IPhoneMessaging.SendMessageWithReplyAsync).</summary>
    Question,

    /// <summary>The answer to a Question.</summary>
    Answer,

    /// <summary>The latest state (IPhoneMessaging.UpdateApplicationContextAsync).</summary>
    ApplicationContext,

    /// <summary>Something that has to arrive (IPhoneMessaging.TransferUserInfoAsync).</summary>
    UserInfo,

    /// <summary>A file (IPhoneMessaging.TransferFileAsync). Its Values are the metadata.</summary>
    File,
}

/// <summary>What one side sent to the other.</summary>
/// <param name="Kind">How it was sent.</param>
/// <param name="Values">What was sent.</param>
public sealed record PhoneMessage(PhoneMessageKind Kind, IReadOnlyDictionary<string, string> Values);

/// <summary>
/// The phone with its app, for an app with Kebechet.Watchious.Messaging. TestDevice says whether it is in reach.
/// </summary>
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

    /// <summary>What the watch app sent and the phone has, the oldest first.</summary>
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

    /// <summary>The phone app's answer to a question, or its reply to a message.</summary>
    /// <remarks>
    /// Null for none, on which a question waits in vain. Until a test sets it, the app's Simulation/phone.json answers, and
    /// else a question gets its own values back.
    /// </remarks>
    public Func<IReadOnlyDictionary<string, string>, IReadOnlyDictionary<string, string>?>? Answer
    {
        set => _phone.FindReply = value is null ? null : text =>
        {
            var reply = value(Read(text));
            return reply is null ? null : JsonSerializer.Serialize(reply);
        };
    }

    /// <summary>
    /// Sends something from the phone app to the watch app: a Message, a Question, whose Answer shows up in Received, the
    /// ApplicationContext or a UserInfo.
    /// </summary>
    /// <remarks>
    /// The watch app gets it on another thread, as on a watch. While the two are out of reach, only the last two arrive, and
    /// later.
    /// </remarks>
    /// <param name="kind">How to send it.</param>
    /// <param name="values">What to send.</param>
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
