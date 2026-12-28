using Watchious.Glance;

namespace Watchious.Samples.Counter;

/// <summary>The sound in workouts as a toggle in the Control Center of an Apple Watch. Its name and icons are in the app's project.</summary>
public sealed class SoundToggle(WorkoutSound sound) : IControlToggle
{
    public const string Id = "sound";

    public Task<bool> GetIsOnAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(sound.IsOn);
    }

    public Task SetIsOnAsync(bool isOn, CancellationToken cancellationToken)
    {
        return sound.SetAsync(isOn);
    }
}
