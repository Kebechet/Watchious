using Watchious.Essentials;
using Watchious.Glance;

namespace Watchious.Samples.Counter;

// Whoever changes it, both show it: the Settings page, and the Control Center of an Apple Watch (SoundToggle.cs).
public sealed class WorkoutSound(IPreferences preferences, IControlToggles toggles)
{
    private const string Key = "workout-sound";

    // On any thread.
    public event EventHandler? Changed;

    public bool IsOn => preferences.Get(Key, true);

    public async Task SetAsync(bool isOn)
    {
        preferences.Set(Key, isOn);
        Changed?.Invoke(this, EventArgs.Empty);
        await toggles.UpdateAsync(SoundToggle.Id);
    }
}
