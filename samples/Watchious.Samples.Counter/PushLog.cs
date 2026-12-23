using Watchious.Essentials;
using Watchious.Push;

namespace Watchious.Samples.Counter;

// Notes each push, also when no page is open. One with only data and the key "say" becomes a notification with the actions of
// the reminders.
public sealed class PushLog(IPreferences preferences, ILocalNotifications notifications) : IPushHandler
{
    private const string PushesKey = "sample_pushes";

    public static IReadOnlyList<string> GetPushes(IPreferences preferences)
    {
        return preferences.Get(PushesKey, "")!.Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    public async Task OnReceivedAsync(PushMessage message, CancellationToken cancellationToken)
    {
        var data = string.Join(", ", message.Data.Select(value => $"{value.Key}={value.Value}"));
        Add($"{message.Title ?? "data"}: {message.Body} {data}");
        if (message.Title is null && message.Data.TryGetValue("say", out var text))
        {
            await notifications.ShowAsync(new LocalNotification(30, "From the server", text) { CategoryId = Reminders.CategoryId });
        }
    }

    public Task OnTokenChangedAsync(string token, CancellationToken cancellationToken)
    {
        Add($"token: {token}");
        return Task.CompletedTask;
    }

    private void Add(string line)
    {
        preferences.Set(PushesKey, string.Join('\n', GetPushes(preferences).TakeLast(4).Append($"{DateTime.Now:HH:mm:ss} {line}")));
    }
}
