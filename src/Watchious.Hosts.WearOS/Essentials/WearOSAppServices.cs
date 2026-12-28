using System.Collections.Concurrent;
using System.Globalization;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using Android.Provider;
using Android.Speech.Tts;
using Android.Views;
using Watchious.Essentials;
using AudioAttributes = Android.Media.AudioAttributes;
using Locale = Watchious.Essentials.Locale;
using Uri = Android.Net.Uri;

namespace Watchious.Hosts.WearOS.Essentials;

internal sealed class WearOSAppInfo(Context context) : IAppInfo
{
    private readonly Lazy<PackageInfo> _package = new(() => ReadPackage(context));

    public string Name => context.ApplicationInfo?.LoadLabel(context.PackageManager!) ?? "";

    public string PackageName => context.PackageName ?? "";

    public string VersionString => _package.Value.VersionName ?? "";

    // "1.2" or "1" from ApplicationDisplayVersion.
    public Version Version
    {
        get
        {
            var text = VersionString;
            return Version.TryParse(text.Contains('.') ? text : text + ".0", out var version) ? version : new Version(0, 0);
        }
    }

    public string BuildString => _package.Value.LongVersionCode.ToString(CultureInfo.InvariantCulture);

    public void ShowSettingsUI()
    {
        using var intent = new Intent(Settings.ActionApplicationDetailsSettings, Uri.FromParts("package", PackageName, null));
        intent.AddFlags(ActivityFlags.NewTask);
        try
        {
            context.StartActivity(intent);
        }
        catch (ActivityNotFoundException)
        {
            throw new FeatureNotSupportedException("This watch has no settings page for an app.");
        }
    }

    private static PackageInfo ReadPackage(Context context)
    {
        var packageManager = context.PackageManager!;
        var packageName = context.PackageName!;
        return OperatingSystem.IsAndroidVersionAtLeast(33)
            ? packageManager.GetPackageInfo(packageName, PackageManager.PackageInfoFlags.Of(0L))!
            : packageManager.GetPackageInfo(packageName, 0)!;
    }
}

// MAUI's folders on Android: the app's files and cache folders.
internal sealed class WearOSFileSystem(Context context) : IFileSystem
{
    public string CacheDirectory => context.CacheDir!.AbsolutePath;

    public string AppDataDirectory => context.FilesDir!.AbsolutePath;

    public Task<Stream> OpenAppPackageFileAsync(string filename)
    {
        try
        {
            return Task.FromResult(context.Assets!.Open(AppPackageFile.GetPath(filename)));
        }
        catch (Java.IO.FileNotFoundException)
        {
            throw AppPackageFile.NotFound(filename);
        }
    }

    public Task<bool> AppPackageFileExistsAsync(string filename)
    {
        try
        {
            using var stream = context.Assets!.Open(AppPackageFile.GetPath(filename));
            return Task.FromResult(true);
        }
        catch (Java.IO.FileNotFoundException)
        {
            return Task.FromResult(false);
        }
    }
}

internal sealed class WearOSDeviceDisplay : IDeviceDisplay, IDisposable
{
    private readonly Context _context;
    private readonly WearOSScreen _screen;
    private readonly WatchEvents _events;
    private readonly ConfigurationCallbacks _callbacks;
    private bool _keepScreenOn;
    private DisplayInfo _lastDisplayInfo;

    public WearOSDeviceDisplay(Context context, WearOSScreen screen, WatchEvents events)
    {
        _context = context;
        _screen = screen;
        _events = events;
        _lastDisplayInfo = MainDisplayInfo;
        _callbacks = new ConfigurationCallbacks(OnConfigurationChanged);
        screen.ActivityChanged += OnActivityChanged;
        context.RegisterComponentCallbacks(_callbacks);
    }

    public event EventHandler<DisplayInfoChangedEventArgs>? MainDisplayInfoChanged;

    public DisplayInfo MainDisplayInfo
    {
        get
        {
            var metrics = _context.Resources!.DisplayMetrics!;
            return new DisplayInfo(metrics.WidthPixels, metrics.HeightPixels, metrics.Density);
        }
    }

    public bool KeepScreenOn
    {
        get => _keepScreenOn;
        set
        {
            var activity = _screen.Activity;
            if (activity is null && value)
            {
                throw new InvalidOperationException("The app's screen isn't open, so it can't be kept on.");
            }

            _keepScreenOn = value;
            activity?.RunOnUiThread(() => Apply(activity, value));
        }
    }

    public void Dispose()
    {
        _screen.ActivityChanged -= OnActivityChanged;
        _context.UnregisterComponentCallbacks(_callbacks);
    }

    // Most configuration changes, such as another language, leave the screen as it was.
    private void OnConfigurationChanged()
    {
        var displayInfo = MainDisplayInfo;
        if (displayInfo == _lastDisplayInfo)
        {
            return;
        }

        _lastDisplayInfo = displayInfo;
        _events.Raise(MainDisplayInfoChanged, this, new DisplayInfoChangedEventArgs(displayInfo));
    }

    private void OnActivityChanged(Activity? activity)
    {
        if (activity is not null && _keepScreenOn)
        {
            Apply(activity, true);
        }
    }

    private static void Apply(Activity activity, bool keepScreenOn)
    {
        if (keepScreenOn)
        {
            activity.Window?.AddFlags(WindowManagerFlags.KeepScreenOn);
        }
        else
        {
            activity.Window?.ClearFlags(WindowManagerFlags.KeepScreenOn);
        }
    }

    private sealed class ConfigurationCallbacks(Action changed) : Java.Lang.Object, IComponentCallbacks
    {
        public void OnConfigurationChanged(Configuration newConfig)
        {
            changed();
        }

        public void OnLowMemory()
        {
        }
    }
}

// Android's TextToSpeech, started on first use. A text is one or more utterances, which the engine's progress listener
// completes by their ids. The pitch and the language are the engine's, so each text sets them.
internal sealed class WearOSTextToSpeech : ITextToSpeech, IDisposable
{
    private readonly Context _context;
    private readonly Lock _lock = new();
    private readonly ConcurrentDictionary<string, TaskCompletionSource> _utterances = new();
    private Task<TextToSpeech>? _engine;
    private int _lastUtterance;

    public WearOSTextToSpeech(Context context)
    {
        _context = context;
        // The first start after the watch's own takes the engine about ten seconds, so it begins with the page that injects this
        // service. A failure is for the first call, which tries again.
        _ = GetEngineAsync().ContinueWith(engine => engine.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
    }

    public async Task<IEnumerable<Locale>> GetLocalesAsync()
    {
        var engine = await GetEngineAsync();
        var languages = engine.AvailableLanguages ?? [];
        return languages
            .Select(locale => new Locale(locale.Language, string.IsNullOrEmpty(locale.Country) ? null : locale.Country, locale.DisplayName, locale.ToLanguageTag()))
            .ToList();
    }

    public async Task SpeakAsync(string text, SpeechOptions? options = null, CancellationToken cancelToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        options ??= new SpeechOptions();
        options.Validate();
        cancelToken.ThrowIfCancellationRequested();
        var engine = await GetEngineAsync();

        // The attributes that Android gives speech by itself. A focus which another sound takes changes nothing, as the engine can't
        // pause, and the sound may be the app's own.
        using var attributes = new AudioAttributes.Builder().SetUsage(Android.Media.AudioUsageKind.Media)!
            .SetContentType(Android.Media.AudioContentType.Speech)!.Build()!;
        var focus = new AudioFocus(attributes, AudioFocus.GetGain(options.OtherAudio));
        focus.Request();
        try
        {
            await SpeakAsync(engine, text, options, cancelToken);
        }
        finally
        {
            focus.Abandon();
        }
    }

    private async Task SpeakAsync(TextToSpeech engine, string text, SpeechOptions options, CancellationToken cancelToken)
    {
        var utterances = Queue(engine, SpeechText.Split(text, TextToSpeech.MaxSpeechInputLength), options);

        // Registered once the text is queued, so that a cancel which came first stops it too. Cancelling ends the wait
        // itself, as an engine whose process died never reports back; stopping ends whatever the watch is saying, as
        // TextToSpeech stops all of its queue.
        await using var cancelling = cancelToken.Register(() => Cancel(engine, utterances.Keys, cancelToken));
        await Task.WhenAll(utterances.Values);
    }

    private Dictionary<string, Task> Queue(TextToSpeech engine, List<string> parts, SpeechOptions options)
    {
        var locale = options.Locale;
        var language = locale is null
            ? Java.Util.Locale.Default
            : Java.Util.Locale.ForLanguageTag(locale.Country is null ? locale.Language : $"{locale.Language}-{locale.Country}");
        using var parameters = new Bundle();
        if (options.Volume is not null)
        {
            parameters.PutFloat(TextToSpeech.Engine.KeyParamVolume, options.Volume.Value);
        }

        var utterances = new Dictionary<string, Task>();
        // Another text must neither change the language in between nor get between two parts of this one.
        lock (_lock)
        {
            // A language the engine lacks would otherwise be read in the previous one.
            var availability = engine.SetLanguage(language);
            if (availability is LanguageAvailableResult.MissingData or LanguageAvailableResult.NotSupported)
            {
                throw new FeatureNotSupportedException($"The watch's text-to-speech engine can't speak {language.ToLanguageTag()}.");
            }

            // Android takes only a positive pitch; 0 is the lowest of the API's range.
            engine.SetPitch(Math.Max(options.Pitch ?? ReadSetting(Settings.Secure.TtsDefaultPitch), 0.1f));
            engine.SetSpeechRate(options.Rate ?? ReadSetting(Settings.Secure.TtsDefaultRate));
            foreach (var part in parts)
            {
                var id = (++_lastUtterance).ToString(CultureInfo.InvariantCulture);
                var spoken = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _utterances[id] = spoken;
                utterances[id] = spoken.Task;
                if (engine.Speak(part, QueueMode.Add, parameters, id) != OperationResult.Success)
                {
                    Cancel(engine, utterances.Keys, CancellationToken.None);
                    throw new InvalidOperationException("The text-to-speech engine didn't take the text.");
                }
            }
        }

        return utterances;
    }

    public void Dispose()
    {
        Task<TextToSpeech> engine;
        lock (_lock)
        {
            engine = _engine!;
        }

        // Also one that is still starting.
        _ = engine.ContinueWith(
            started => started.Result.Shutdown(),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnRanToCompletion | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    // What the user chose in the watch's settings, which an engine can't go back to by itself once an app has set something else.
    private float ReadSetting(string name)
    {
        return Settings.Secure.GetInt(_context.ContentResolver, name, 100) / 100f;
    }

    // A start that failed (no engine yet) is tried again on the next call, as an engine can be installed meanwhile.
    private Task<TextToSpeech> GetEngineAsync()
    {
        lock (_lock)
        {
            if (_engine is null || _engine.IsFaulted)
            {
                _engine = StartEngineAsync();
            }

            return _engine;
        }
    }

    private async Task<TextToSpeech> StartEngineAsync()
    {
        var initialized = new TaskCompletionSource<OperationResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var engine = new TextToSpeech(_context, new InitListener(initialized));
        var status = await initialized.Task;
        if (status != OperationResult.Success)
        {
            engine.Shutdown();
            throw new FeatureNotSupportedException("This watch has no text-to-speech engine.");
        }

        engine.SetOnUtteranceProgressListener(new ProgressListener(this));
        return engine;
    }

    private void Cancel(TextToSpeech engine, IEnumerable<string> ids, CancellationToken cancelToken)
    {
        engine.Stop();
        foreach (var id in ids)
        {
            if (_utterances.TryRemove(id, out var spoken))
            {
                spoken.TrySetCanceled(cancelToken);
            }
        }
    }

    private void Finish(string? utteranceId, Exception? error, bool isStopped)
    {
        if (utteranceId is null || !_utterances.TryRemove(utteranceId, out var spoken))
        {
            return;
        }

        if (error is not null)
        {
            spoken.TrySetException(error);
        }
        else if (isStopped)
        {
            spoken.TrySetCanceled();
        }
        else
        {
            spoken.TrySetResult();
        }
    }

    private sealed class InitListener(TaskCompletionSource<OperationResult> initialized) : Java.Lang.Object, TextToSpeech.IOnInitListener
    {
        public void OnInit(OperationResult status)
        {
            initialized.TrySetResult(status);
        }
    }

    private sealed class ProgressListener(WearOSTextToSpeech owner) : UtteranceProgressListener
    {
        public override void OnStart(string? utteranceId)
        {
        }

        public override void OnDone(string? utteranceId)
        {
            owner.Finish(utteranceId, error: null, isStopped: false);
        }

        [Obsolete("Android calls OnError(string, int) since API 21; it stays abstract.")]
        public override void OnError(string? utteranceId)
        {
            owner.Finish(utteranceId, new InvalidOperationException("The text-to-speech engine failed."), isStopped: false);
        }

        public override void OnError(string? utteranceId, TextToSpeechError errorCode)
        {
            owner.Finish(utteranceId, new InvalidOperationException($"The text-to-speech engine failed ({errorCode})."), isStopped: false);
        }

        public override void OnStop(string? utteranceId, bool interrupted)
        {
            owner.Finish(utteranceId, error: null, isStopped: true);
        }
    }
}
