using Microsoft.Extensions.Hosting;
using Watchious.Essentials;

namespace Watchious.Samples.Counter;

// Notes what happens to the app's session. A hosted service, so that it also does without a page, in an app that its alarm
// started.
public sealed class SessionLog(IRuntimeSession session, IPreferences preferences) : IHostedService
{
    private const string LinesKey = "sample_session";

    public event EventHandler? Changed;

    public IReadOnlyList<string> Lines => preferences.Get(LinesKey, "")!.Split('\n', StringSplitOptions.RemoveEmptyEntries);

    public void Add(string line)
    {
        preferences.Set(LinesKey, string.Join('\n', Lines.TakeLast(5).Append($"{DateTime.Now:HH:mm:ss} {line}")));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        session.Expiring += OnExpiring;
        session.Ended += OnEnded;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        session.Expiring -= OnExpiring;
        session.Ended -= OnEnded;
        return Task.CompletedTask;
    }

    private void OnExpiring(object? sender, EventArgs args)
    {
        Add("Expiring");
    }

    private void OnEnded(object? sender, RuntimeSessionEndedEventArgs args)
    {
        Add($"Ended: {args.Reason}");
    }
}
