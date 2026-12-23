using Android.Content;
using Android.Media;
using Android.OS;
using Android.Runtime;

namespace Watchious.Hosts.WearOS.Essentials;

// Two strong pulses, again and again. As an alarm, so that it also comes in Do Not Disturb and with the app closed.
internal sealed class WearOSAlarmVibration(Context context)
{
    private static readonly TimeSpan LongestPulse = TimeSpan.FromMilliseconds(400);

    private readonly Vibrator? _vibrator = OperatingSystem.IsAndroidVersionAtLeast(31)
        ? context.GetSystemService(Context.VibratorManagerService)?.JavaCast<VibratorManager>().DefaultVibrator
        : context.GetSystemService(Context.VibratorService)?.JavaCast<Vibrator>();

    public void Start(TimeSpan repeatEvery)
    {
        if (_vibrator is null)
        {
            return;
        }

        var pulse = (long)Math.Min(LongestPulse.TotalMilliseconds, repeatEvery.TotalMilliseconds / 4);
        var rest = (long)repeatEvery.TotalMilliseconds - (3 * pulse);
        using var effect = VibrationEffect.CreateWaveform([0, pulse, pulse, pulse, rest], 0)!;
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            _vibrator.Vibrate(effect, VibrationAttributes.CreateForUsage((int)VibrationAttributesUsageType.Alarm));
            return;
        }

#pragma warning disable CA1422
        _vibrator.Vibrate(effect, new AudioAttributes.Builder().SetUsage(AudioUsageKind.Alarm)!.Build());
#pragma warning restore CA1422
    }

    public void Stop()
    {
        _vibrator?.Cancel();
    }
}
