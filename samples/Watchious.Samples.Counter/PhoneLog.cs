using Watchious.Essentials;
using Watchious.Messaging;

namespace Watchious.Samples.Counter;

// Keeps what the phone sent, also while the app was closed.
public sealed class PhoneLog(IPreferences preferences) : IPhoneMessageHandler
{
    private const string LinesKey = "sample_phone";

    public static IReadOnlyList<string> GetLines(IPreferences preferences)
    {
        return preferences.Get(LinesKey, "")!.Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    public Task OnUserInfoReceivedAsync(IReadOnlyDictionary<string, string> userInfo, CancellationToken cancellationToken)
    {
        Add("info", userInfo);
        return Task.CompletedTask;
    }

    public Task OnMessageReceivedAsync(PhoneMessageReceivedEventArgs message, CancellationToken cancellationToken)
    {
        Add("message", message.Message);
        return message.ExpectsReply
            ? message.ReplyAsync(new Dictionary<string, string> { ["answer"] = "Fine, says the watch" })
            : Task.CompletedTask;
    }

    private void Add(string kind, IReadOnlyDictionary<string, string> values)
    {
        var line = $"{DateTime.Now:HH:mm:ss} {kind} {string.Join(", ", values.Select(pair => $"{pair.Key}={pair.Value}"))}";
        preferences.Set(LinesKey, string.Join('\n', GetLines(preferences).TakeLast(5).Append(line)));
    }
}
