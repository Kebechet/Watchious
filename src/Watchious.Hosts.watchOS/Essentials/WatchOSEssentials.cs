using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;
using Watchious.Hosting;

namespace Watchious.Hosts.watchOS.Essentials;

internal static class WatchOSEssentials
{
    public static void AddTo(IServiceCollection services)
    {
        WatchOSCallbacks.Register();
        var isDebugBuild = WatchOSNative.IsDebugBuild() != 0;
        services.AddSingleton(new PlatformBuild(isDebugBuild));
        services.AddLogging(logging => logging
            .AddProvider(new UnifiedLogLoggerProvider())
            .UseBuildDefaults(isDebugBuild));
        services.AddSingleton<IPermissions, WatchOSPermissions>();
        services.AddSingleton<IHaptics, WatchOSHaptics>();
        services.AddSingleton<IVibration, WatchOSVibration>();
        services.AddSingleton<IDeviceInfo, WatchOSDeviceInfo>();
        services.AddSingleton<IBattery, WatchOSBattery>();
        services.AddSingleton<IThermalStatus, WatchOSThermalStatus>();
        services.AddSingleton<IWaterLock, WatchOSWaterLock>();
        services.AddSingleton<IConnectivity, WatchOSConnectivity>();
        services.AddSingleton<IPreferences, WatchOSPreferences>();
        services.AddSingleton<ISecureStorage, WatchOSSecureStorage>();
        services.AddSingleton<IAppLifecycle, WatchOSAppLifecycle>();
        services.AddSingleton<IAmbientMode, WatchOSAmbientMode>();
        services.AddSingleton<ILocalNotifications, WatchOSLocalNotifications>();
        services.AddSingleton<IBackgroundTasks, WatchOSBackgroundTasks>();
        services.AddSingleton<IBackgroundTransfers, WatchOSBackgroundTransfers>();
        services.AddSingleton<IGeolocation, WatchOSGeolocation>();
        services.AddSingleton<IAccelerometer, WatchOSAccelerometer>();
        services.AddSingleton<IGyroscope, WatchOSGyroscope>();
        services.AddSingleton<IMagnetometer, WatchOSMagnetometer>();
        services.AddSingleton<ICompass, WatchOSCompass>();
        services.AddSingleton<IBarometer, WatchOSBarometer>();
        services.AddSingleton<IOrientationSensor, WatchOSOrientationSensor>();
        services.AddSingleton<IOffBodySensor, WatchOSOffBodySensor>();
        services.AddSingleton<IHardwareButtons, WatchOSHardwareButtons>();
        services.AddSingleton<IPedometer, WatchOSPedometer>();
        services.AddSingleton<IAltimeter, WatchOSAltimeter>();
        services.AddSingleton<IDeviceMotion, WatchOSDeviceMotion>();
        services.AddSingleton<IDeviceDisplay, WatchOSDeviceDisplay>();
        services.AddSingleton<IRuntimeSession, WatchOSRuntimeSession>();
        services.AddSingleton<IAppInfo, WatchOSAppInfo>();
        services.AddSingleton<IFileSystem, WatchOSFileSystem>();
        services.AddSingleton<ILauncher, WatchOSLauncher>();
        services.AddSingleton<IBrowser, WatchOSBrowser>();
        services.AddSingleton<IWebAuthenticator, WatchOSWebAuthenticator>();
        services.AddSingleton<ITextToSpeech, WatchOSTextToSpeech>();
        services.AddSingleton<ISpeechToText, WatchOSSpeechToText>();
        services.AddSingleton<ISemanticScreenReader, WatchOSSemanticScreenReader>();
        services.AddSingleton<IAccessibilitySettings, WatchOSAccessibilitySettings>();
    }
}

internal sealed class WatchOSHaptics : IHaptics
{
    // The host maps HapticFeedback's values to WatchKit's haptic types.
    public void Play(HapticFeedback feedback)
    {
        WatchOSNative.HapticsPlay((int)feedback);
    }
}

internal sealed class WatchOSVibration : Vibration
{
    public override bool IsSupported => false;

    protected override void VibratePlatform(TimeSpan duration)
    {
    }

    protected override void CancelPlatform()
    {
    }
}

internal sealed class WatchOSDeviceInfo : IDeviceInfo
{
    private readonly Lazy<string> _model = new(() => WatchOSNative.TakeString(WatchOSNative.DeviceString(WatchOSNative.DeviceModel)) ?? "");
    private readonly Lazy<Version> _osVersion = new(ReadOSVersion);

    public WatchPlatform Platform => WatchPlatform.watchOS;

    public string Manufacturer => "Apple";

    public string Model => _model.Value;

    public string Name => WatchOSNative.TakeString(WatchOSNative.DeviceString(WatchOSNative.DeviceName)) ?? "";

    public DeviceIdiom Idiom => DeviceIdiom.Watch;

    public DeviceType DeviceType => WatchOSNative.DeviceState(WatchOSDeviceState.IsSimulator) != 0 ? DeviceType.Virtual : DeviceType.Physical;

    public Version OSVersion => _osVersion.Value;

    public bool IsRoundScreen => false;

    public WatchSide? WristSide => ReadSide(WatchOSDeviceState.IsWornOnRightWrist);

    public WatchSide? CrownSide => ReadSide(WatchOSDeviceState.IsCrownOnRightSide);

    private static WatchSide ReadSide(WatchOSDeviceState isRight)
    {
        return WatchOSNative.DeviceState(isRight) != 0 ? WatchSide.Right : WatchSide.Left;
    }

    // watchOS reports "27.2" or "27.2.1".
    private static Version ReadOSVersion()
    {
        var text = WatchOSNative.TakeString(WatchOSNative.DeviceString(WatchOSNative.DeviceSystemVersion)) ?? "";
        return Version.TryParse(text.Contains('.') ? text : text + ".0", out var version) ? version : new Version(0, 0);
    }
}

internal sealed class WatchOSConnectivity : IConnectivity
{
    // Always, as watchOS doesn't tell. NWPathMonitor, which does it on the other Apple platforms, stays "unsatisfied" in a
    // watch app that is online: https://developer.apple.com/documentation/technotes/tn3135-low-level-networking-on-watchos
    // It works in the simulator only. None or Unknown would stop every app that checks for Internet before a request.
    public NetworkAccess NetworkAccess => NetworkAccess.Internet;
}

internal sealed class WatchOSPreferences : StringPreferences
{
    public override bool ContainsKey(string key)
    {
        return WatchOSNative.PreferencesContains(key) != 0;
    }

    public override void Remove(string key)
    {
        WatchOSNative.PreferencesRemove(key);
    }

    public override void Clear()
    {
        WatchOSNative.PreferencesClear();
    }

    protected override string? GetString(string key)
    {
        return WatchOSNative.TakeString(WatchOSNative.PreferencesGet(key));
    }

    protected override void SetString(string key, string value)
    {
        WatchOSNative.PreferencesSet(key, value);
    }
}
