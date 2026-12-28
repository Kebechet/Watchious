using Android.App;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;
using Watchious.Hosting;

[assembly: UsesPermission(Android.Manifest.Permission.Vibrate)]
[assembly: UsesPermission(Android.Manifest.Permission.AccessNetworkState)]
// .NET for Android adds this one to debuggable builds only, so without it every request of a Release app fails.
[assembly: UsesPermission(Android.Manifest.Permission.Internet)]

namespace Watchious.Hosts.WearOS.Essentials;

internal static class WearOSEssentials
{
    // Services that listen to the platform are created by the container, which disposes them, and so stops their
    // listening, with the app.
    public static void AddTo(IServiceCollection services, WearOSScreen screen, WearOSPermissions permissions)
    {
        var context = Application.Context;
        services.AddSingleton(new PlatformBuild(ComposeWatchiousHost.IsDebuggable));
        services.AddLogging(logging => logging
            .AddProvider(new LogcatLoggerProvider())
            .UseBuildDefaults(ComposeWatchiousHost.IsDebuggable));

        services.AddSingleton<IPermissions>(permissions);
        services.AddSingleton<IRuntimePermissions>(permissions);
        services.AddSingleton<IAppActivity>(screen);
        services.AddSingleton<IHaptics>(new WearOSHaptics(context));
        services.AddSingleton<IVibration>(new WearOSVibration(context));
        services.AddSingleton<IDeviceInfo>(new WearOSDeviceInfo(context));
        services.AddSingleton<IBattery>(provider => new WearOSBattery(context, provider.GetRequiredService<WatchEvents>()));
        services.AddSingleton<IThermalStatus>(provider => new WearOSThermalStatus(context, provider.GetRequiredService<WatchEvents>()));
        services.AddSingleton<IWaterLock, WearOSWaterLock>();
        services.AddSingleton<IHardwareButtons>(provider => new WearOSHardwareButtons(context, provider.GetRequiredService<WatchEvents>()));
        services.AddSingleton<IConnectivity>(new WearOSConnectivity(context));
        services.AddSingleton<IPreferences>(new WearOSPreferences(context));
        services.AddSingleton<ISecureStorage>(new WearOSSecureStorage(context));

        var appLifecycle = new WearOSAppLifecycle(screen);
        services.AddSingleton<IAppLifecycle>(provider =>
        {
            appLifecycle.Events = provider.GetRequiredService<WatchEvents>();
            return appLifecycle;
        });
        services.AddSingleton(provider => new WearOSAmbientMode(screen, appLifecycle, provider.GetRequiredService<WatchEvents>()));
        services.AddSingleton<IAmbientMode>(provider => provider.GetRequiredService<WearOSAmbientMode>());
        services.AddSingleton<WearOSCrashes>();
        services.AddSingleton<ILocalNotifications>(provider => new WearOSLocalNotifications(
            context, permissions, provider.GetRequiredService<NotificationResponses>(), provider.GetRequiredService<NotificationOptions>()));
        services.AddSingleton<IBackgroundTasks>(provider => new WearOSBackgroundTasks(context, provider.GetRequiredService<BackgroundTaskRegistry>()));
        services.AddSingleton(provider => new WearOSBackgroundTransfers(context, provider.GetRequiredService<ILogger<WearOSBackgroundTransfers>>()));
        services.AddSingleton<IBackgroundTransfers>(provider => provider.GetRequiredService<WearOSBackgroundTransfers>());
        services.AddSingleton(provider => new WearOSBackgroundLocation(context, permissions, provider.GetRequiredService<WatchiousTexts>()));
        services.AddSingleton(provider => new WearOSBackgroundRecording(context, permissions, provider.GetRequiredService<WatchiousTexts>()));
        services.AddSingleton<IBackgroundRecording>(provider => provider.GetRequiredService<WearOSBackgroundRecording>());
        services.AddSingleton<IGeolocation>(provider => new WearOSGeolocation(
            context, permissions, provider.GetRequiredService<WearOSBackgroundLocation>(), provider.GetRequiredService<WatchEvents>(), TimeProvider.System));

        services.AddSingleton<IAccelerometer>(provider => new WearOSAccelerometer(context, provider.GetRequiredService<WatchEvents>()));
        services.AddSingleton<IGyroscope>(provider => new WearOSGyroscope(context, provider.GetRequiredService<WatchEvents>()));
        services.AddSingleton<IMagnetometer>(provider => new WearOSMagnetometer(context, provider.GetRequiredService<WatchEvents>()));
        services.AddSingleton<ICompass>(provider => new WearOSCompass(context, provider.GetRequiredService<WatchEvents>()));
        services.AddSingleton<IBarometer>(provider => new WearOSBarometer(context, provider.GetRequiredService<WatchEvents>()));
        services.AddSingleton<IOrientationSensor>(provider => new WearOSOrientationSensor(context, provider.GetRequiredService<WatchEvents>()));
        services.AddSingleton<IOffBodySensor>(provider => new WearOSOffBodySensor(context, provider.GetRequiredService<WatchEvents>()));
        services.AddSingleton<IPedometer>(provider => new WearOSPedometer(context, provider.GetRequiredService<WatchEvents>(), permissions));
        services.AddSingleton<IAltimeter>(provider => new WearOSAltimeter(context, provider.GetRequiredService<WatchEvents>(), TimeProvider.System));
        services.AddSingleton<IDeviceMotion>(provider => new WearOSDeviceMotion(context, provider.GetRequiredService<WatchEvents>()));

        services.AddSingleton<IDeviceDisplay>(provider => new WearOSDeviceDisplay(context, screen, provider.GetRequiredService<WatchEvents>()));
        services.AddSingleton<IRuntimeSession>(provider => new WearOSRuntimeSession(
            context, permissions, provider.GetRequiredService<IAppLifecycle>(), provider, provider.GetRequiredService<WatchEvents>()));
        services.AddSingleton<IAppInfo>(new WearOSAppInfo(context));
        services.AddSingleton<IFileSystem>(new WearOSFileSystem(context));
        services.AddSingleton<ILauncher>(provider => new WearOSLauncher(context, provider.GetRequiredService<ILogger<WearOSLauncher>>()));
        services.AddSingleton<IBrowser>(new WearOSBrowser(context));
        services.AddSingleton<IWebAuthenticator>(new WearOSWebAuthenticator(context));
        services.AddSingleton<ITextToSpeech>(_ => new WearOSTextToSpeech(context));
        services.AddSingleton<ISpeechToText>(provider => new WearOSSpeechToText(screen, provider.GetRequiredService<ILogger<WearOSSpeechToText>>()));
        services.AddSingleton<ISemanticScreenReader>(new WearOSSemanticScreenReader(context));
        services.AddSingleton<IAccessibilitySettings>(provider => new WearOSAccessibilitySettings(context, provider.GetRequiredService<WatchEvents>()));
    }
}
