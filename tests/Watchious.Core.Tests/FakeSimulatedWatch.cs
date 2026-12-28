using Watchious.Essentials;

namespace Watchious.Core.Tests;

// The preview's watch, whose sensors tick when a test says so.
internal sealed class FakeSimulatedWatch : ISimulatedWatch
{
    private readonly List<Action> _ticks = [];

    public Location? Location { get; set; }

    public bool IsTicking => _ticks.Count > 0;

    public bool IsAppleWatch { get; init; }

    public TimeProvider Clock { get; init; } = TimeProvider.System;

    public bool IsHeartRateStrapNear { get; set; }

    public bool CanRecordInBackground { get; init; }

    public double HeartRate { get; set; } = 60;

    // What the user answers to a title and a message.
    public Func<string, string, Task<bool>> Confirm { get; set; } = (_, _) => Task.FromResult(true);

    public void Tick()
    {
        _ticks.ToList().ForEach(tick => tick());
    }

    public SimulatedUser ReadUser()
    {
        return new SimulatedUser(HeartRate, 0, 0, 0, Location);
    }

    public IDisposable Every(TimeSpan interval, Action tick)
    {
        _ticks.Add(tick);
        return new Subscription(() => _ticks.Remove(tick));
    }

    public bool? IsAllowed(string permission)
    {
        return null;
    }

    public bool Ask(string permission)
    {
        return false;
    }

    public Task<bool> ConfirmAsync(string title, string message, string accept, string cancel)
    {
        return Confirm(title, message);
    }

    private sealed class Subscription(Action end) : IDisposable
    {
        public void Dispose()
        {
            end();
        }
    }
}
