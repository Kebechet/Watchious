using Android.Content;
using Android.OS;
using Android.Runtime;

namespace Watchious.Hosts.WearOS.Essentials;

internal static class WearOSVibrator
{
    public static Vibrator? Of(Context context)
    {
        return OperatingSystem.IsAndroidVersionAtLeast(31)
            ? context.GetSystemService(Context.VibratorManagerService)?.JavaCast<VibratorManager>().DefaultVibrator
            : context.GetSystemService(Context.VibratorService)?.JavaCast<Vibrator>();
    }
}
