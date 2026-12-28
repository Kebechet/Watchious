using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Hosting;
using Watchious.Navigation;

namespace Watchious.Preview;

// Stand-ins for the watch APIs, so pages that use them run in the preview.
internal static class PreviewEssentials
{
    private static readonly bool IsDebugBuild =
        Assembly.GetEntryAssembly()?.GetCustomAttribute<DebuggableAttribute>()?.IsJITOptimizerDisabled ?? false;

    public static void AddTo(IServiceCollection services, PreviewWatch watch, TimeSpan? runtimeSessionDuration = null)
    {
        services.AddSingleton(new PlatformBuild(IsDebugBuild));
        services.AddLogging(logging => logging
            .AddSimpleConsole(options => options.SingleLine = true)
            .UseBuildDefaults(IsDebugBuild));

        services.AddSingleton(provider => new PreviewPermissions(watch, provider.GetRequiredService<ILoggerFactory>()));
        services.AddSingleton<IPermissions>(provider => LivePermissions.Create(watch, provider.GetRequiredService<PreviewPermissions>()));
        services.AddSingleton<IHaptics>(provider => new PreviewHaptics(watch, provider.GetRequiredService<ILoggerFactory>()));
        services.AddSingleton<IVibration>(provider => new PreviewVibration(watch, provider.GetRequiredService<ILoggerFactory>()));
        services.AddSingleton<IDeviceInfo>(new PreviewDeviceInfo(watch));
        services.AddSingleton<IBattery>(provider => new PreviewBattery(watch, provider.GetRequiredService<WatchEvents>()));
        services.AddSingleton<IThermalStatus>(provider => new PreviewThermalStatus(watch, provider.GetRequiredService<WatchEvents>()));
        services.AddSingleton<IWaterLock>(provider => new PreviewWaterLock(watch, provider.GetRequiredService<ILoggerFactory>()));
        services.AddSingleton<ILauncher>(provider => new PreviewLauncher(watch, provider.GetRequiredService<ILoggerFactory>()));
        services.AddSingleton<IBrowser, PreviewBrowser>();
        services.AddSingleton<IWebAuthenticator>(provider => new PreviewWebAuthenticator(
            watch, provider.GetRequiredService<DialogService>(), PreviewLog(provider.GetRequiredService<ILoggerFactory>())));
        services.AddSingleton<IConnectivity>(new PreviewConnectivity(watch));
        services.AddSingleton<IPreferences>(watch.Storage.Preferences);
        services.AddSingleton<ISecureStorage>(watch.Storage.SecureStorage);
        services.AddSingleton<IAppLifecycle>(provider => new PreviewAppLifecycle(watch, provider.GetRequiredService<WatchEvents>()));
        services.AddSingleton<IAmbientMode>(provider => new PreviewAmbientMode(
            watch, Events(provider), Clock(provider)));
        services.AddSingleton(provider => new PreviewLocalNotifications(
            watch,
            provider.GetRequiredService<IPermissions>(),
            provider.GetRequiredService<NotificationResponses>(),
            provider.GetRequiredService<NotificationOptions>(),
            provider.GetRequiredService<NotificationViews>(),
            PreviewLog(provider.GetRequiredService<ILoggerFactory>()),
            Clock(provider)));
        services.AddSingleton<ILocalNotifications>(provider => provider.GetRequiredService<PreviewLocalNotifications>());
        services.AddSingleton<IBackgroundTasks, PreviewBackgroundTasks>();
        services.AddSingleton<IBackgroundTransfers, PreviewBackgroundTransfers>();
        services.AddSingleton(provider => new SimulatedMovement(watch, PreviewLog(provider.GetRequiredService<ILoggerFactory>()), Clock(provider)));
        services.AddSingleton<ISimulatedWatch>(provider => new SimulatedWatch(
            watch,
            Movement(provider),
            provider.GetRequiredService<PreviewPermissions>(),
            provider.GetRequiredService<DialogService>(),
            Clock(provider),
            provider.GetRequiredService<PreviewAppInfo>().HasBackgroundRecording));
        services.AddSingleton(new SimulatedPhone(watch));
        services.AddSingleton<ISimulatedPhone>(provider => provider.GetRequiredService<SimulatedPhone>());
        services.AddSingleton(new SimulatedWatchFace(watch));
        services.AddSingleton<ISimulatedWatchFace>(provider => provider.GetRequiredService<SimulatedWatchFace>());
        services.AddSingleton(new SimulatedShortcuts(watch));
        services.AddSingleton<ISimulatedShortcuts>(provider => provider.GetRequiredService<SimulatedShortcuts>());
        services.AddSingleton<IGeolocation>(provider => new PreviewGeolocation(
            watch,
            Movement(provider),
            provider.GetRequiredService<IPermissions>(),
            Events(provider),
            Clock(provider),
            provider.GetRequiredService<PreviewAppInfo>().HasBackgroundLocation,
            PreviewLog(provider.GetRequiredService<ILoggerFactory>())));
        services.AddSingleton<IAccelerometer>(provider => new PreviewAccelerometer(watch, Movement(provider), Events(provider), Clock(provider)));
        services.AddSingleton<IGyroscope>(provider => new PreviewGyroscope(watch, Movement(provider), Events(provider), Clock(provider)));
        services.AddSingleton<IMagnetometer>(provider => new PreviewMagnetometer(watch, Movement(provider), Events(provider), Clock(provider)));
        services.AddSingleton<ICompass>(provider => new PreviewCompass(watch, Movement(provider), Events(provider), Clock(provider)));
        services.AddSingleton<IBarometer>(provider => new PreviewBarometer(watch, Movement(provider), Events(provider), Clock(provider)));
        services.AddSingleton<IOrientationSensor>(provider => new PreviewOrientationSensor(watch, Movement(provider), Events(provider), Clock(provider)));
        services.AddSingleton<IOffBodySensor>(provider => new PreviewOffBodySensor(watch, provider.GetRequiredService<WatchEvents>()));
        services.AddSingleton(provider => new PreviewHardwareButtons(watch, Events(provider), PreviewLog(provider.GetRequiredService<ILoggerFactory>())));
        services.AddSingleton<IHardwareButtons>(provider => provider.GetRequiredService<PreviewHardwareButtons>());
        services.AddSingleton<IPedometer>(provider => new PreviewPedometer(
            watch, Movement(provider), provider.GetRequiredService<IPermissions>(), Events(provider), Clock(provider)));
        services.AddSingleton<IAltimeter>(provider => new PreviewAltimeter(
            watch, Movement(provider), provider.GetRequiredService<IPermissions>(), Events(provider), Clock(provider)));
        services.AddSingleton<IDeviceMotion>(provider => new PreviewDeviceMotion(watch, Movement(provider), Events(provider), Clock(provider)));
        services.AddSingleton<IDeviceDisplay>(provider => new PreviewDeviceDisplay(
            watch, provider.GetRequiredService<WatchEvents>(), provider.GetRequiredService<ILoggerFactory>()));
        services.AddSingleton<IRuntimeSession>(provider => new PreviewRuntimeSession(
            provider,
            provider.GetRequiredService<WatchEvents>(),
            provider.GetRequiredService<ILoggerFactory>(),
            watch.Platform,
            provider.GetRequiredService<PreviewAppInfo>().RuntimeSessionKind,
            Clock(provider),
            runtimeSessionDuration));
        services.AddSingleton(provider => new PreviewAppInfo(
            watch.AppAssembly, watch, provider.GetRequiredService<ILoggerFactory>()));
        services.AddSingleton<IAppInfo>(provider => provider.GetRequiredService<PreviewAppInfo>());
        services.AddSingleton<IFileSystem>(provider => new PreviewFileSystem(watch, provider.GetRequiredService<PreviewAppInfo>()));
        services.AddSingleton<ITextToSpeech, PreviewTextToSpeech>();
        services.AddSingleton<ISpeechToText>(provider => new PreviewSpeechToText(provider.GetRequiredService<DialogService>()));
        services.AddSingleton<ISemanticScreenReader>(provider => new PreviewSemanticScreenReader(watch, provider.GetRequiredService<ILoggerFactory>()));
        services.AddSingleton<IAccessibilitySettings>(provider => new PreviewAccessibilitySettings(watch, provider.GetRequiredService<WatchEvents>()));
    }

    private static ILogger PreviewLog(ILoggerFactory loggers)
    {
        return loggers.CreateLogger("Watchious.Preview");
    }

    private static SimulatedMovement Movement(IServiceProvider provider)
    {
        return provider.GetRequiredService<SimulatedMovement>();
    }

    private static WatchEvents Events(IServiceProvider provider)
    {
        return provider.GetRequiredService<WatchEvents>();
    }

    private static TimeProvider Clock(IServiceProvider provider)
    {
        return provider.GetService<TimeProvider>() ?? TimeProvider.System;
    }

    // "16" too, which Version can't read.
    private static Version ParseVersion(string text)
    {
        return Version.TryParse(text.Contains('.') ? text : text + ".0", out var version) ? version : new Version(0, 0);
    }

    private static FeatureNotSupportedException NotInThePreview(string feature)
    {
        return new FeatureNotSupportedException($"The preview has no {feature}; run the app on a watch or an emulator.");
    }

    private sealed class PreviewHaptics(PreviewWatch watch, ILoggerFactory loggers) : IHaptics
    {
        public void Play(HapticFeedback feedback)
        {
            watch.OnHapticPlayed(feedback);
            watch.Live?.PlayHaptic(feedback);
            PreviewLog(loggers).LogInformation("Haptic {Feedback}", feedback);
        }
    }

    private sealed class PreviewVibration(PreviewWatch watch, ILoggerFactory loggers) : Vibration
    {
        public override bool IsSupported => watch.Platform == PreviewPlatform.WearOS;

        protected override void VibratePlatform(TimeSpan duration)
        {
            watch.Live?.Vibrate(duration);
            PreviewLog(loggers).LogInformation("Vibration of {Duration} ms", duration.TotalMilliseconds);
        }

        protected override void CancelPlatform()
        {
            watch.Live?.StopVibrating();
            PreviewLog(loggers).LogInformation("Vibration cancelled");
        }
    }

    private sealed class PreviewDeviceInfo(PreviewWatch watch) : IDeviceInfo
    {
        public WatchPlatform Platform => watch.Platform == PreviewPlatform.watchOS ? WatchPlatform.watchOS : WatchPlatform.WearOS;

        public string Manufacturer => watch.Device.Manufacturer;

        public string Model => watch.Device.Model;

        public string Name => watch.Device.Name;

        public DeviceIdiom Idiom => DeviceIdiom.Watch;

        public DeviceType DeviceType => watch.Device.IsVirtual ? DeviceType.Virtual : DeviceType.Physical;

        public Version OSVersion => ParseVersion(watch.Device.SystemVersion);

        public bool IsRoundScreen => watch.Screen.IsRound;

        public WatchSide? WristSide => watch.Device.WristSide;

        public WatchSide? CrownSide => watch.Device.CrownSide;
    }

    // Opens nothing on the computer: the log has the links.
    private sealed class PreviewLauncher(PreviewWatch watch, ILoggerFactory loggers) : ILauncher
    {
        private bool IsAppleWatch => watch.Platform == PreviewPlatform.watchOS;

        public Task<bool> CanOpenAsync(Uri uri)
        {
            return Task.FromResult(Link.IsAppleWatchLink(uri));
        }

        public Task<bool> OpenAsync(Uri uri)
        {
            var isOpened = Link.IsAppleWatchLink(uri) || Link.IsWebPage(uri);
            if (isOpened)
            {
                PreviewLog(loggers).LogInformation("Opens {Link} on the watch", uri.AbsoluteUri);
            }

            return Task.FromResult(isOpened);
        }

        public Task<OpenOnPhoneResult> OpenOnPhoneAsync(Uri uri)
        {
            Link.ThrowIfRelative(uri);
            if (IsAppleWatch)
            {
                Link.ThrowIfNotForAppleWatch(uri);
            }

            PreviewLog(loggers).LogInformation(IsAppleWatch ? "Offers {Link} on the iPhone" : "Opens {Link} on the phone", uri.AbsoluteUri);
            return Task.FromResult(IsAppleWatch ? OpenOnPhoneResult.Offered : OpenOnPhoneResult.Opened);
        }
    }

    private sealed class PreviewBrowser : IBrowser
    {
        public Task<bool> OpenAsync(Uri uri)
        {
            Link.ThrowIfNoWebPage(uri);
            return Task.FromResult(false);
        }
    }

    // The page stays usable.
    private sealed class PreviewWaterLock(PreviewWatch watch, ILoggerFactory loggers) : IWaterLock
    {
        public bool IsSupported => watch.Platform == PreviewPlatform.watchOS;

        public bool IsEnabled => false;

        public void Enable()
        {
            if (!IsSupported)
            {
                throw new FeatureNotSupportedException("Wear OS lets no app turn its touch lock on.");
            }

            PreviewLog(loggers).LogInformation("Water Lock");
        }
    }

    private sealed class PreviewBackgroundTasks : IBackgroundTasks
    {
        public bool IsSupported => false;

        public void Schedule(BackgroundTaskRequest request)
        {
            throw NotInThePreview("background tasks");
        }

        public void Cancel(string id)
        {
        }
    }

    private sealed class PreviewDeviceDisplay : IDeviceDisplay, IDisposable
    {
        private readonly PreviewWatch _watch;
        private readonly WatchEvents _events;
        private readonly ILoggerFactory _loggers;
        private bool _keepScreenOn;

        public PreviewDeviceDisplay(PreviewWatch watch, WatchEvents events, ILoggerFactory loggers)
        {
            _watch = watch;
            _events = events;
            _loggers = loggers;
            watch.ScreenChanged += OnScreenChanged;
        }

        public event EventHandler<DisplayInfoChangedEventArgs>? MainDisplayInfoChanged;

        public DisplayInfo MainDisplayInfo => _watch.Screen.Display;

        public bool KeepScreenOn
        {
            get => _keepScreenOn;
            set
            {
                _keepScreenOn = value;
                _watch.Live?.KeepScreenOn(value);
                PreviewLog(_loggers).LogInformation("Keep the screen on: {KeepScreenOn}", value);
            }
        }

        public void Dispose()
        {
            _watch.ScreenChanged -= OnScreenChanged;
        }

        private void OnScreenChanged()
        {
            _events.Raise(MainDisplayInfoChanged, this, new DisplayInfoChangedEventArgs(MainDisplayInfo));
        }
    }

    // The app's name and version as Watchious.Sdk stamps them into a preview build, from ApplicationTitle,
    // ApplicationId, ApplicationDisplayVersion and ApplicationVersion.
    private sealed class PreviewAppInfo(Assembly? app, PreviewWatch watch, ILoggerFactory loggers) : IAppInfo
    {
        public string Name => Metadata("WatchiousApplicationTitle") ?? app?.GetName().Name ?? "";

        public string PackageName => Metadata("WatchiousApplicationId") ?? app?.GetName().Name ?? "";

        public string VersionString => Metadata("WatchiousApplicationDisplayVersion") ?? "1.0";

        public Version Version
        {
            get
            {
                return ParseVersion(VersionString);
            }
        }

        public string BuildString => Metadata("WatchiousApplicationVersion") ?? "1";

        public void ShowSettingsUI()
        {
            if (watch.Platform == PreviewPlatform.watchOS)
            {
                throw new FeatureNotSupportedException("watchOS lets no app open its settings.");
            }

            if (!watch.Settings.IsSimulated)
            {
                watch.Live?.ShowAppSettings();
            }

            PreviewLog(loggers).LogInformation("The app's settings open");
        }

        public bool HasBackgroundLocation => Metadata("WatchiousBackgroundLocation") == "true";

        public bool HasBackgroundRecording => Metadata("WatchiousBackgroundRecording") == "true";

        public RuntimeSessionKind? RuntimeSessionKind =>
            Enum.TryParse<RuntimeSessionKind>(Metadata("WatchiousRuntimeSession"), out var kind) ? kind : null;

        private string? Metadata(string key)
        {
            var value = app?.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(attribute => attribute.Key == key)?.Value;
            return string.IsNullOrEmpty(value) ? null : value;
        }
    }

    private sealed class PreviewFileSystem(PreviewWatch watch, PreviewAppInfo appInfo) : IFileSystem
    {
        public string CacheDirectory => Folder("Cache");

        public string AppDataDirectory => Folder("AppData");

        private static string PackageDirectory => Path.Combine(AppContext.BaseDirectory, "Resources", "Raw");

        public Task<Stream> OpenAppPackageFileAsync(string filename)
        {
            return Task.FromResult(AppPackageFile.Open(PackageDirectory, filename));
        }

        public Task<bool> AppPackageFileExistsAsync(string filename)
        {
            return Task.FromResult(AppPackageFile.Find(PackageDirectory, filename) is not null);
        }

        private string Folder(string name)
        {
            var folder = watch.Storage.Folder ?? Path.Combine(Path.GetTempPath(), "Watchious preview", appInfo.PackageName);
            return Directory.CreateDirectory(Path.Combine(folder, name)).FullName;
        }
    }

    private sealed class PreviewSemanticScreenReader(PreviewWatch watch, ILoggerFactory loggers) : ISemanticScreenReader
    {
        public void Announce(string text)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(text);
            watch.Live?.Announce(text);
            PreviewLog(loggers).LogInformation("The screen reader says \"{Text}\"", text);
        }
    }

    // Asks for the words in a prompt, where the developer types them and a watch in live mode takes them by voice too.
    private sealed class PreviewSpeechToText(DialogService dialogs) : ISpeechToText
    {
        public async Task<string?> ListenAsync(
            string? prompt = null,
            CultureInfo? culture = null,
            IReadOnlyList<string>? suggestions = null,
            CancellationToken cancellationToken = default)
        {
            var title = string.IsNullOrEmpty(prompt) ? "Say something" : prompt;
            var text = await dialogs.PromptAsync(
                title, null, null, null, "Type what you say", int.MaxValue, Keyboard.Default, "", cancellationToken);
            return string.IsNullOrEmpty(text) ? null : text;
        }
    }

    // Writes what a watch would say.
    private sealed class PreviewTextToSpeech(ILoggerFactory loggers) : ITextToSpeech
    {
        public Task<IEnumerable<Locale>> GetLocalesAsync()
        {
            return Task.FromResult<IEnumerable<Locale>>([]);
        }

        public Task SpeakAsync(string text, SpeechOptions? options = null, CancellationToken cancelToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(text);
            options?.Validate();
            cancelToken.ThrowIfCancellationRequested();
            PreviewLog(loggers).LogInformation("Says \"{Text}\"", text);
            return Task.CompletedTask;
        }
    }
}
