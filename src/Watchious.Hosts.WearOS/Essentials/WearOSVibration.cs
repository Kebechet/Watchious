using Android.Content;
using Android.OS;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

internal sealed class WearOSVibration(Context context) : Vibration
{
    private readonly Vibrator? _vibrator = WearOSVibrator.Of(context);

    public override bool IsSupported => _vibrator is not null && _vibrator.HasVibrator;

    protected override void VibratePlatform(TimeSpan duration)
    {
        using var effect = VibrationEffect.CreateOneShot((long)duration.TotalMilliseconds, VibrationEffect.DefaultAmplitude);
        _vibrator!.Vibrate(effect);
    }

    protected override void CancelPlatform()
    {
        _vibrator!.Cancel();
    }
}
