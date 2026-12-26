namespace Watchious.Essentials;

// The phone beside the preview's and live mode's watch, as their page shows and sets it, for Watchious.Messaging. Nobody registers
// one on a real watch. Values are a JSON object as text.
internal interface ISimulatedPhone
{
    // As IPhoneMessaging.IsPhoneReachableAsync.
    bool IsReachable { get; }

    bool IsAppInstalled { get; }

    // Of either.
    event Action? Changed;

    // Something that the user sends from the phone.
    event Action<PhoneDelivery, string>? Sending;

    // The app project's Simulation/phone.json. Null without one.
    string? ReadScript();

    // A test's own answers, instead of the script's: from a message to its reply, or null for none.
    Func<string, string?>? FindReply { get; }

    // The phone app has got it.
    void Receive(PhoneDelivery delivery, string values);

    // For the page's list of what went from one to the other.
    void Show(PhoneDelivery delivery, string values, bool isFromWatch, string? note = null);
}

internal enum PhoneDelivery
{
    Message,
    // A message that waits for an Answer.
    Question,
    Answer,
    ApplicationContext,
    UserInfo,
    File,
}
