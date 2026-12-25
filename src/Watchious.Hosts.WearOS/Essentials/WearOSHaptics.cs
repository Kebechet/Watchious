using Android.Content;
using Android.OS;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

internal sealed class WearOSHaptics(Context context) : IHaptics
{
    private readonly Vibrator? _vibrator = WearOSVibrator.Of(context);

    public void Play(HapticFeedback feedback)
    {
        if (_vibrator is null || !_vibrator.HasVibrator)
        {
            return;
        }

        var pattern = HapticPattern.Of(feedback);
        using var effect = HasPrimitivesOf(pattern) ? Compose(pattern.Steps) : VibrationEffect.CreateWaveform(pattern.Rhythm, -1);
        _vibrator.Vibrate(effect);
    }

    private bool HasPrimitivesOf(HapticPattern pattern)
    {
        return _vibrator!.AreAllPrimitivesSupported([.. pattern.Steps.Select(step => (int)step.Primitive).Distinct()]);
    }

    private static VibrationEffect Compose(HapticStep[] steps)
    {
        using var composition = VibrationEffect.StartComposition();
        foreach (var step in steps)
        {
            composition.AddPrimitive((int)step.Primitive, 1, step.Delay);
        }

        return composition.Compose();
    }
}
