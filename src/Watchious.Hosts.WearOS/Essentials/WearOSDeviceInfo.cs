using Android.Content;
using Android.OS;
using Android.Provider;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

internal sealed class WearOSDeviceInfo(Context context) : IDeviceInfo
{
    public WatchPlatform Platform => WatchPlatform.WearOS;

    public string Manufacturer => Build.Manufacturer ?? "";

    public string Model => Build.Model ?? "";

    public string Name => Settings.Global.GetString(context.ContentResolver, Settings.Global.DeviceName) ?? Model;

    public DeviceIdiom Idiom => DeviceIdiom.Watch;

    // The names of the emulator's virtual hardware. Android tells an app nothing better.
    public DeviceType DeviceType => Build.Hardware is "ranchu" or "goldfish" ? DeviceType.Virtual : DeviceType.Physical;

    // The release is "14" or "13.1", and Version needs at least a major and a minor part.
    public Version OSVersion
    {
        get
        {
            var release = Build.VERSION.Release ?? "";
            return Version.TryParse(release.Contains('.') ? release : release + ".0", out var version)
                ? version
                : new Version(0, 0);
        }
    }

    public bool IsRoundScreen => context.Resources?.Configuration?.IsScreenRound ?? false;

    public WatchSide? WristSide => null;

    public WatchSide? CrownSide => null;
}
