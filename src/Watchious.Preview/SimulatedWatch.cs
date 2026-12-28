using Watchious.Essentials;
using Watchious.Navigation;

namespace Watchious.Preview;

internal sealed class SimulatedWatch(
    PreviewWatch watch, SimulatedMovement movement, PreviewPermissions permissions, DialogService dialogs, TimeProvider clock, bool canRecordInBackground)
    : ISimulatedWatch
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

    public Task<bool> ConfirmAsync(string title, string message, string accept, string cancel)
    {
        return dialogs.DisplayAlertAsync(title, message, accept, cancel);
    }
}
