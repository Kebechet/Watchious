using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;
using Watchious.Hosting;

namespace Watchious.Preview;

// Stand-ins for the watch APIs, so pages that use them run in the preview.
internal static class PreviewEssentials
{
    // Shared by all page loads, as preferences and secrets outlive an app's restarts on a watch.
    private static readonly PreviewPreferences Preferences = new();
    private static readonly PreviewSecureStorage SecureStorage = new();

    private static readonly bool IsDebugBuild =
        Assembly.GetEntryAssembly()?.GetCustomAttribute<DebuggableAttribute>()?.IsJITOptimizerDisabled ?? false;

    public static void AddTo(IServiceCollection services, PreviewWatch watch, TimeSpan? runtimeSessionDuration = null)
    {
        services.AddSingleton(new PlatformBuild(IsDebugBuild));
        services.AddLogging(logging => logging
            .AddSimpleConsole(options => options.SingleLine = true)
            .UseBuildDefaults(IsDebugBuild));

        services.AddSingleton<IPermissions>(provider => new PreviewPermissions(watch, provider.GetRequiredService<ILoggerFactory>()));
        services.AddSingleton<IHaptics, PreviewHaptics>();
        services.AddSingleton<IVibration>(provider => new PreviewVibration(watch, provider.GetRequiredService<ILoggerFactory>()));
        services.AddSingleton<IDeviceInfo>(new PreviewDeviceInfo(watch));
        services.AddSingleton<IBattery, PreviewBattery>();
        services.AddSingleton<IThermalStatus, PreviewThermalStatus>();
        services.AddSingleton<IWaterLock>(provider => new PreviewWaterLock(watch, provider.GetRequiredService<ILoggerFactory>()));
        services.AddSingleton<ILauncher>(provider => new PreviewLauncher(watch, provider.GetRequiredService<ILoggerFactory>()));
        services.AddSingleton<IBrowser, PreviewBrowser>();
        services.AddSingleton<IConnectivity, PreviewConnectivity>();
        services.AddSingleton<IPreferences>(Preferences);
        services.AddSingleton<ISecureStorage>(SecureStorage);
        services.AddSingleton<IAppLifecycle, PreviewAppLifecycle>();
        services.AddSingleton<IAmbientMode>(provider => new PreviewAmbientMode(
            watch, provider.GetRequiredService<WatchEvents>(), provider.GetService<TimeProvider>() ?? TimeProvider.System));
        services.AddSingleton<ILocalNotifications, PreviewLocalNotifications>();
        services.AddSingleton<IBackgroundTasks, PreviewBackgroundTasks>();
        services.AddSingleton<IBackgroundTransfers, PreviewBackgroundTransfers>();
        services.AddSingleton<IGeolocation, PreviewGeolocation>();
        services.AddSingleton<IAccelerometer, PreviewAccelerometer>();
        services.AddSingleton<IGyroscope, PreviewGyroscope>();
        services.AddSingleton<IMagnetometer, PreviewMagnetometer>();
        services.AddSingleton<ICompass, PreviewCompass>();
        services.AddSingleton<IBarometer, PreviewBarometer>();
        services.AddSingleton<IOrientationSensor, PreviewOrientationSensor>();
        services.AddSingleton<IOffBodySensor, PreviewOffBodySensor>();
        services.AddSingleton<IPedometer, PreviewPedometer>();
        services.AddSingleton<IDeviceDisplay>(provider => new PreviewDeviceDisplay(
            watch, provider.GetRequiredService<WatchEvents>(), provider.GetRequiredService<ILoggerFactory>()));
        services.AddSingleton<IRuntimeSession>(provider => new PreviewRuntimeSession(
            provider,
            provider.GetRequiredService<WatchEvents>(),
            provider.GetRequiredService<ILoggerFactory>(),
            watch.Platform,
            provider.GetRequiredService<PreviewAppInfo>().RuntimeSessionKind,
            runtimeSessionDuration));
        services.AddSingleton(provider => new PreviewAppInfo(
            Assembly.GetEntryAssembly(), watch, provider.GetRequiredService<ILoggerFactory>()));
        services.AddSingleton<IAppInfo>(provider => provider.GetRequiredService<PreviewAppInfo>());
        services.AddSingleton<IFileSystem, PreviewFileSystem>();
        services.AddSingleton<ITextToSpeech, PreviewTextToSpeech>();
        services.AddSingleton<ISemanticScreenReader, PreviewSemanticScreenReader>();
        services.AddSingleton<IAccessibilitySettings>(provider => new PreviewAccessibilitySettings(watch, provider.GetRequiredService<WatchEvents>()));
    }

    private static ILogger PreviewLog(ILoggerFactory loggers)
    {
        return loggers.CreateLogger("Watchious.Preview");
    }

    private static FeatureNotSupportedException NotInThePreview(string feature)
    {
        return new FeatureNotSupportedException($"The preview has no {feature}; run the app on a watch or an emulator.");
    }

    private sealed class PreviewHaptics(ILoggerFactory loggers) : IHaptics
    {
        public void Play(HapticFeedback feedback)
        {
            PreviewLog(loggers).LogInformation("Haptic {Feedback}", feedback);
        }
    }

    private sealed class PreviewVibration(PreviewWatch watch, ILoggerFactory loggers) : Vibration
    {
        public override bool IsSupported => watch.Platform == PreviewPlatform.WearOS;

        protected override void VibratePlatform(TimeSpan duration)
        {
            PreviewLog(loggers).LogInformation("Vibration of {Duration} ms", duration.TotalMilliseconds);
        }

        protected override void CancelPlatform()
        {
            PreviewLog(loggers).LogInformation("Vibration cancelled");
        }
    }

    private sealed class PreviewDeviceInfo(PreviewWatch watch) : IDeviceInfo
    {
        public WatchPlatform Platform => watch.Platform == PreviewPlatform.watchOS ? WatchPlatform.watchOS : WatchPlatform.WearOS;

        public string Manufacturer => "Watchious";

        public string Model => "Preview";

        public string Name => "Preview";

        public DeviceIdiom Idiom => DeviceIdiom.Watch;

        public DeviceType DeviceType => DeviceType.Virtual;

        public Version OSVersion => Environment.Version;

        public bool IsRoundScreen => watch.Screen.IsRound;

        public WatchSide? WristSide => watch.Platform == PreviewPlatform.watchOS ? WatchSide.Left : null;

        public WatchSide? CrownSide => watch.Platform == PreviewPlatform.watchOS ? WatchSide.Right : null;
    }

    private sealed class PreviewBattery(WatchEvents events) : Battery(events)
    {
        public override EnergySaverStatus EnergySaverStatus => EnergySaverStatus.Off;

        protected override BatteryInfo Info => new(0.8, BatteryState.Discharging, BatteryPowerSource.Battery);

        protected override void StartInfo()
        {
        }

        protected override void StopInfo()
        {
        }

        protected override void StartEnergySaverStatus()
        {
        }

        protected override void StopEnergySaverStatus()
        {
        }
    }

    private sealed class PreviewThermalStatus(WatchEvents events) : ThermalStatus(events)
    {
        public override ThermalState State => ThermalState.Nominal;

        protected override void Start()
        {
        }

        protected override void Stop()
        {
        }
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
                PreviewLog(loggers).LogInformation("Opens {Link} on the watch", uri);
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

            PreviewLog(loggers).LogInformation(IsAppleWatch ? "Offers {Link} on the iPhone" : "Opens {Link} on the phone", uri);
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

    private sealed class PreviewConnectivity : IConnectivity
    {
        public NetworkAccess NetworkAccess => NetworkAccess.Internet;
    }

    // A page in the browser is always on screen and in use.
    private sealed class PreviewAppLifecycle : IAppLifecycle
    {
        public AppState State => AppState.Active;

        public event EventHandler<AppStateChangedEventArgs>? StateChanged
        {
            add { }
            remove { }
        }
    }

    private sealed class PreviewSecureStorage : ISecureStorage
    {
        private readonly ConcurrentDictionary<string, string> _values = new();

        public Task<string?> GetAsync(string key)
        {
            return Task.FromResult(_values.TryGetValue(key, out var value) ? value : null);
        }

        public Task SetAsync(string key, string value)
        {
            _values[key] = value;
            return Task.CompletedTask;
        }

        public bool Remove(string key)
        {
            return _values.TryRemove(key, out _);
        }

        public void RemoveAll()
        {
            _values.Clear();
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

    private sealed class PreviewLocalNotifications : ILocalNotifications
    {
        public event EventHandler<NotificationTappedEventArgs>? NotificationTapped
        {
            add { }
            remove { }
        }

        public event EventHandler<NotificationActionEventArgs>? ActionInvoked
        {
            add { }
            remove { }
        }

        public bool IsSupported => false;

        public Task<bool> RequestPermissionAsync()
        {
            return Task.FromResult(false);
        }

        public bool CanScheduleExactAlarms => false;

        public Task<bool> RequestExactAlarmPermissionAsync()
        {
            return Task.FromResult(false);
        }

        public Task ShowAsync(LocalNotification notification)
        {
            throw NotInThePreview("notifications");
        }

        public Task<IReadOnlyList<LocalNotification>> GetPendingAsync()
        {
            return Task.FromResult<IReadOnlyList<LocalNotification>>([]);
        }

        public void Cancel(int id)
        {
        }

        public void CancelAll()
        {
        }
    }

    private sealed class PreviewGeolocation : IGeolocation
    {
        public bool IsSupported => false;

        public bool HasGps => false;

        public bool IsListeningForeground => false;

        public event EventHandler<GeolocationLocationChangedEventArgs>? LocationChanged
        {
            add { }
            remove { }
        }

        public event EventHandler<GeolocationListeningFailedEventArgs>? ListeningFailed
        {
            add { }
            remove { }
        }

        public Task<Location?> GetLastKnownLocationAsync()
        {
            throw NotInThePreview("location");
        }

        public Task<Location?> GetLocationAsync(GeolocationRequest? request = null, CancellationToken cancellationToken = default)
        {
            throw NotInThePreview("location");
        }

        public Task<bool> StartListeningForegroundAsync(GeolocationListeningRequest request)
        {
            throw NotInThePreview("location");
        }

        public void StopListeningForeground()
        {
        }
    }

    private abstract class PreviewSensor(string name)
    {
        public bool IsSupported => false;

        public bool IsMonitoring => false;

        public void Start(SensorSpeed sensorSpeed)
        {
            throw NotInThePreview(name);
        }

        public void Stop()
        {
        }
    }

    private sealed class PreviewAccelerometer() : PreviewSensor("accelerometer"), IAccelerometer
    {
        public event EventHandler<AccelerometerChangedEventArgs>? ReadingChanged
        {
            add { }
            remove { }
        }
    }

    private sealed class PreviewGyroscope() : PreviewSensor("gyroscope"), IGyroscope
    {
        public event EventHandler<GyroscopeChangedEventArgs>? ReadingChanged
        {
            add { }
            remove { }
        }
    }

    private sealed class PreviewMagnetometer() : PreviewSensor("magnetometer"), IMagnetometer
    {
        public event EventHandler<MagnetometerChangedEventArgs>? ReadingChanged
        {
            add { }
            remove { }
        }
    }

    private sealed class PreviewCompass() : PreviewSensor("compass"), ICompass
    {
        public event EventHandler<CompassChangedEventArgs>? ReadingChanged
        {
            add { }
            remove { }
        }
    }

    private sealed class PreviewBarometer() : PreviewSensor("barometer"), IBarometer
    {
        public event EventHandler<BarometerChangedEventArgs>? ReadingChanged
        {
            add { }
            remove { }
        }
    }

    private sealed class PreviewOrientationSensor() : PreviewSensor("orientation sensor"), IOrientationSensor
    {
        public event EventHandler<OrientationSensorChangedEventArgs>? ReadingChanged
        {
            add { }
            remove { }
        }
    }

    private sealed class PreviewPreferences : StringPreferences
    {
        private readonly ConcurrentDictionary<string, string> _values = new();

        public override bool ContainsKey(string key)
        {
            return _values.ContainsKey(key);
        }

        public override void Remove(string key)
        {
            _values.TryRemove(key, out _);
        }

        public override void Clear()
        {
            _values.Clear();
        }

        protected override string? GetString(string key)
        {
            return _values.TryGetValue(key, out var value) ? value : null;
        }

        protected override void SetString(string key, string value)
        {
            _values[key] = value;
        }
    }
    private sealed class PreviewOffBodySensor : IOffBodySensor
    {
        public bool IsSupported => false;

        public bool IsMonitoring => false;

        public event EventHandler<OffBodyChangedEventArgs>? ReadingChanged
        {
            add { }
            remove { }
        }

        public void Start()
        {
            throw NotInThePreview("off-body sensor");
        }

        public void Stop()
        {
        }
    }

    private sealed class PreviewPedometer : IPedometer
    {
        public bool IsSupported => false;

        public bool IsMonitoring => false;

        public event EventHandler<PedometerChangedEventArgs>? ReadingChanged
        {
            add { }
            remove { }
        }

        public Task StartAsync()
        {
            throw NotInThePreview("pedometer");
        }

        public void Stop()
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
                var text = VersionString;
                return Version.TryParse(text.Contains('.') ? text : text + ".0", out var version) ? version : new Version(0, 0);
            }
        }

        public string BuildString => Metadata("WatchiousApplicationVersion") ?? "1";

        public void ShowSettingsUI()
        {
            if (watch.Platform == PreviewPlatform.watchOS)
            {
                throw new FeatureNotSupportedException("watchOS lets no app open its settings.");
            }

            PreviewLog(loggers).LogInformation("The app's settings open");
        }

        public RuntimeSessionKind? RuntimeSessionKind =>
            Enum.TryParse<RuntimeSessionKind>(Metadata("WatchiousRuntimeSession"), out var kind) ? kind : null;

        private string? Metadata(string key)
        {
            var value = app?.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(attribute => attribute.Key == key)?.Value;
            return string.IsNullOrEmpty(value) ? null : value;
        }
    }

    // Folders of the app's own under the computer's temporary folder.
    private sealed class PreviewFileSystem(PreviewAppInfo appInfo) : IFileSystem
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
            return Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "Watchious preview", appInfo.PackageName, name)).FullName;
        }
    }

    private sealed class PreviewSemanticScreenReader(ILoggerFactory loggers) : ISemanticScreenReader
    {
        public void Announce(string text)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(text);
            PreviewLog(loggers).LogInformation("The screen reader says \"{Text}\"", text);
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
            cancelToken.ThrowIfCancellationRequested();
            PreviewLog(loggers).LogInformation("Says \"{Text}\"", text);
            return Task.CompletedTask;
        }
    }
}
