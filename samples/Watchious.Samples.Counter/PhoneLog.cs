using System.Security.Cryptography;
using Watchious.Essentials;
using Watchious.Health;
using Watchious.Messaging;

namespace Watchious.Samples.Counter;

// Keeps what the phone sent, also while the app was closed.
public sealed class PhoneLog(IPreferences preferences) : IPhoneMessageHandler, IPhoneFileHandler
{
    private const string LinesKey = "sample_phone";

    public static IReadOnlyList<string> GetLines(IPreferences preferences)
    {
        return preferences.Get(LinesKey, "")!.Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    public Task OnUserInfoReceivedAsync(IReadOnlyDictionary<string, string> userInfo, CancellationToken cancellationToken)
    {
        // AccountFromPhone gets the tokens in a payload, which belong into no log.
        Add(userInfo.ContainsKey(PhonePayloadExtensions.PayloadKey) ? "info with a payload" : $"info {Describe(userInfo)}");
        return Task.CompletedTask;
    }

    public async Task OnFileReceivedAsync(PhoneFile file, CancellationToken cancellationToken)
    {
        var content = await File.ReadAllBytesAsync(file.Path, cancellationToken);
        Add($"file {file.Name} {content.Length} bytes {Checksum(content)} {Describe(file.Metadata)}");
        File.Delete(file.Path);
    }

    // To compare with the phone's.
    public static string Checksum(byte[] content)
    {
        return Convert.ToHexString(SHA256.HashData(content))[..8];
    }

    public Task OnMessageReceivedAsync(PhoneMessageReceivedEventArgs message, CancellationToken cancellationToken)
    {
        Add(message.TryGetPayload(WorkoutJson.TypeInfo, out var workout)
            ? $"workout {workout.Title}, {workout.DurationSeconds / 60} min"
            : $"message {Describe(message.Message)}");
        return message.ExpectsReply
            ? message.ReplyAsync(new Dictionary<string, string> { ["answer"] = "Fine, says the watch" })
            : Task.CompletedTask;
    }

    public Task OnApplicationContextChangedAsync(IReadOnlyDictionary<string, string> context, CancellationToken cancellationToken)
    {
        Add($"context {Describe(context)}");
        return Task.CompletedTask;
    }

    private void Add(string line)
    {
        preferences.Set(LinesKey, string.Join('\n', GetLines(preferences).TakeLast(5).Append($"{DateTime.Now:HH:mm:ss} {line}")));
    }

    private static string Describe(IReadOnlyDictionary<string, string> values)
    {
        return string.Join(", ", values.Select(pair => $"{pair.Key}={pair.Value}"));
    }
}
