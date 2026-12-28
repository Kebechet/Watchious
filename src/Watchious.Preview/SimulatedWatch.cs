using Watchious.Essentials;

namespace Watchious.Preview;

internal sealed class SimulatedWatch(
    PreviewWatch watch, SimulatedMovement movement, PreviewPermissions permissions, TimeProvider clock, bool canRecordInBackground) : ISimulatedWatch
{
    // In meters, as a GPS outdoors.
    private const double Accuracy = 5;

    public bool IsAppleWatch => watch.Platform == PreviewPlatform.watchOS;

    public TimeProvider Clock => clock;

    public bool IsHeartRateStrapNear => watch.Settings.IsHeartRateStrapNear;

    public bool CanRecordInBackground => canRecordInBackground;

    public SimulatedUser ReadUser()
    {
        var now = movement.Read();
        var location = watch.Settings.IsPositionFound ? now.ToLocation(clock.GetUtcNow(), Accuracy) : null;
        return new SimulatedUser(now.HeartRate, now.Distance, now.Steps, now.Speed, location);
    }

    public IDisposable Every(TimeSpan interval, Action tick)
    {
        return new PreviewTicker(clock, interval, tick);
    }

    public bool? IsAllowed(string permission)
    {
        return permissions.IsAllowed(permission);
    }

    public bool Ask(string permission)
    {
        return permissions.Ask(permission);
    }
}
