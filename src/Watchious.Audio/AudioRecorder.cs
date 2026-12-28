using Watchious.Essentials;

namespace Watchious.Audio;

internal sealed class AudioRecorder : IAudioRecorder
{
    // AVAudioRecorder takes the format from it.
    private const string Extension = ".m4a";

    private readonly IAudioBackend _backend;
    private readonly IPermissions _permissions;
    private readonly IFileSystem _files;
    private readonly IAppLifecycle _lifecycle;
    private readonly WatchEvents _events;
    private readonly AudioRecorderOptions _options;
    private readonly Lock _lock = new();
    // From StartAsync until StopAsync, also after an interruption.
    private Take? _take;
    private bool _isDisposed;

    public AudioRecorder(
        IAudioBackend backend, IPermissions permissions, IFileSystem files, IAppLifecycle lifecycle, WatchEvents events, AudioRecorderOptions options)
    {
        _backend = backend;
        _permissions = permissions;
        _files = files;
        _lifecycle = lifecycle;
        _events = events;
        _options = options;
        if (options.Background is null)
        {
            _lifecycle.StateChanged += OnAppStateChanged;
        }
    }

    public event EventHandler? Interrupted;

    public bool CanRecordAudio => _backend.CanRecord;

    public bool IsRecording
    {
        get
        {
            var take = _take;
            return take?.Recording is not null && !take.IsInterrupted;
        }
    }

    public Task StartAsync()
    {
        return StartAsync(Path.Combine(_files.CacheDirectory, $"recording-{Guid.NewGuid():N}{Extension}"));
    }

    public async Task StartAsync(string filePath)
    {
        AudioManager.RequireFullPath(filePath);
        if (!filePath.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"'{filePath}' has to end with {Extension}, the format that both watches record.", nameof(filePath));
        }

        if (!_backend.CanRecord)
        {
            throw new FeatureNotSupportedException("This watch has no microphone.");
        }

        if (_options.Background is not null && !_backend.CanRecordInBackground)
        {
            throw new FeatureNotSupportedException("The app's project doesn't allow recording in the background: it needs <WatchiousBackgroundRecording>true</WatchiousBackgroundRecording>.");
        }

        var take = Begin(filePath);
        try
        {
            await _permissions.EnsureAllowedAsync<Permissions.Microphone>("The user doesn't allow the microphone.");
            var recording = await _backend.RecordAsync(filePath, _options, () => OnInterrupted(take));
            if (!Keep(take, recording))
            {
                await recording.StopAsync();
            }
            else if (_options.Background is null && _lifecycle.State == AppState.Background)
            {
                EndOffTheScreen();
            }
        }
        catch
        {
            Forget(take);
            throw;
        }
    }

    public async Task<FileAudioSource> StopAsync()
    {
        Take? take;
        lock (_lock)
        {
            take = _take?.Recording is null ? null : _take;
            _take = take is null ? _take : null;
        }

        if (take is null)
        {
            throw new InvalidOperationException("There is no recording to end: StartAsync hasn't begun one.");
        }

        await take.Recording!.StopAsync();
        return new FileAudioSource(take.FilePath);
    }

    public void Dispose()
    {
        _lifecycle.StateChanged -= OnAppStateChanged;
        Take? take;
        lock (_lock)
        {
            _isDisposed = true;
            take = _take;
            _take = null;
        }

        if (take?.Recording is not null)
        {
            _ = StopUnseenAsync(take.Recording);
        }
    }

    private Take Begin(string filePath)
    {
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            if (_take is not null && !_take.IsInterrupted)
            {
                throw new InvalidOperationException("The recorder already records.");
            }

            _take = new Take(filePath);
            return _take;
        }
    }

    // False when the recorder was disposed while the user answered.
    private bool Keep(Take take, IAudioRecording recording)
    {
        lock (_lock)
        {
            take.Recording = recording;
            return !_isDisposed;
        }
    }

    private void Forget(Take take)
    {
        lock (_lock)
        {
            _take = _take == take ? null : _take;
        }
    }

    private void OnAppStateChanged(object? sender, AppStateChangedEventArgs e)
    {
        if (e.State == AppState.Background)
        {
            EndOffTheScreen();
        }
    }

    // An Apple Watch lets an app with the background mode audio record on, and Android gives one silence, until it notices.
    private void EndOffTheScreen()
    {
        var take = _take;
        if (take?.Recording is null || take.IsInterrupted)
        {
            return;
        }

        _ = StopUnseenAsync(take.Recording);
        OnInterrupted(take);
    }

    private void OnInterrupted(Take take)
    {
        lock (_lock)
        {
            var isKnown = take.IsInterrupted;
            take.IsInterrupted = true;
            if (_take != take || isKnown)
            {
                return;
            }
        }

        _events.Raise(Interrupted, this);
    }

    private async Task StopUnseenAsync(IAudioRecording recording)
    {
        try
        {
            await recording.StopAsync();
        }
        catch (Exception exception)
        {
            _events.ReportFailure(nameof(IAudioRecorder), exception);
        }
    }

    private sealed class Take(string filePath)
    {
        public string FilePath { get; } = filePath;

        // Null while the user is asked.
        public IAudioRecording? Recording { get; set; }

        public bool IsInterrupted { get; set; }
    }
}
