using Watchious.Health;

namespace Watchious.Core.Tests;

// Everything completes at once, so that a test sees what a change of the app's state did right after it.
internal sealed class FakeHeartRateBackend : IHeartRateBackend
{
    private Action<MeasuredHeartRate>? _received;
    private Func<IReadOnlyList<MeasuredHeartRate>, Task>? _receivedInBackground;

    public List<string> Calls { get; } = [];

    public Exception? StartError { get; set; }

    public Task StartAsync(Action<MeasuredHeartRate> received)
    {
        Calls.Add("start");
        _received = received;
        return StartError is null ? Task.CompletedTask : Task.FromException(StartError);
    }

    // A reading can still be on its way, so the fake keeps the callback.
    public Task StopAsync()
    {
        Calls.Add("stop");
        return Task.CompletedTask;
    }

    public Task StartInBackgroundAsync(Func<IReadOnlyList<MeasuredHeartRate>, Task> received)
    {
        Calls.Add("background");
        _receivedInBackground = received;
        return Task.CompletedTask;
    }

    public void Send(double beatsPerMinute, bool isLive = true, DateTimeOffset? time = null)
    {
        _received?.Invoke(new MeasuredHeartRate(beatsPerMinute, time ?? DateTimeOffset.UtcNow, isLive));
    }

    public Task SendInBackgroundAsync(params MeasuredHeartRate[] samples)
    {
        return _receivedInBackground!(samples);
    }
}
