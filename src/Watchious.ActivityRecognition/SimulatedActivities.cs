using Watchious.Essentials;

namespace Watchious.ActivityRecognition;

// What the user of the preview's and live mode's watch is doing, by the speed that the page sets.
internal sealed class SimulatedActivities(ISimulatedWatch watch) : IActivityBackend
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    private readonly Lock _lock = new();
    private IDisposable? _looking;

    public bool IsSupported => true;

    public Task StartAsync(Action<RecognizedActivity> received)
    {
        lock (_lock)
        {
            _looking?.Dispose();
            _looking = watch.Every(Interval, () => received(Read()));
        }

        received(Read());
        return Task.CompletedTask;
    }

    public void Stop()
    {
        lock (_lock)
        {
            _looking?.Dispose();
            _looking = null;
        }
    }

    private RecognizedActivity Read()
    {
        var activity = watch.ReadUser().Speed switch
        {
            0 => UserActivity.Still,
            < SimulatedUser.SlowestRun => UserActivity.Walking,
            < SimulatedUser.SlowestRide => UserActivity.Running,
            < SimulatedUser.SlowestDrive => UserActivity.Cycling,
            _ => UserActivity.InVehicle,
        };
        return new RecognizedActivity(activity, ActivityConfidence.High, watch.Clock.GetUtcNow());
    }
}
