using System.Diagnostics;
using Android.Content;
using Android.Media;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;
using AndroidManager = Android.Media.AudioManager;
using AudioFocus = Watchious.Hosts.WearOS.Essentials.AudioFocus;

namespace Watchious.Audio.WearOS;

// Nobody disposes it, for the reason in AudioFocus.
internal sealed class AndroidRecording : AndroidManager.AudioRecordingCallback, IAudioRecording
{
    // MediaRecorder.stop fails, and leaves a broken file, when no sound has come yet.
    private static readonly TimeSpan Shortest = TimeSpan.FromMilliseconds(500);

    private readonly Context _context;
    private readonly IBackgroundRecording? _background;
    private readonly Action _interrupted;
    private readonly ILogger _logger;
    private readonly MediaRecorder _recorder;
    private readonly AudioFocus _focus;
    private readonly Lock _lock = new();
    private long _start;
    private bool _isOver;

    public AndroidRecording(Context context, IBackgroundRecording? background, Action interrupted, ILogger logger)
    {
        _context = context;
        _background = background;
        _interrupted = interrupted;
        _logger = logger;
        _recorder = OperatingSystem.IsAndroidVersionAtLeast(31) ? new MediaRecorder(context) : new MediaRecorder();
        using var attributes = new AudioAttributes.Builder().SetUsage(AudioUsageKind.Media)!.Build()!;
        _focus = new AudioFocus(attributes, Android.Media.AudioFocus.GainTransientExclusive);
    }

    public void Start(string filePath, AudioRecorderOptions options)
    {
        _recorder.SetAudioSource(AudioSource.Mic);
        _recorder.SetOutputFormat(OutputFormat.Mpeg4);
        _recorder.SetAudioEncoder(AudioEncoder.Aac);
        _recorder.SetAudioSamplingRate(options.SampleRate);
        _recorder.SetAudioEncodingBitRate(options.BitRate);
        _recorder.SetOutputFile(filePath);
        _recorder.Prepare();
        _focus.Request();
        _recorder.Start();
        _start = Stopwatch.GetTimestamp();
        _recorder.Error += OnError;
        _recorder.RegisterAudioRecordingCallback(_context.MainExecutor!, this);
    }

    public async Task StopAsync()
    {
        var missing = Shortest - Stopwatch.GetElapsedTime(_start);
        if (missing > TimeSpan.Zero)
        {
            await Task.Delay(missing);
        }

        // Android writes the rest of the file meanwhile.
        await Task.Run(End);
    }

    public override void OnRecordingConfigChanged(IList<AudioRecordingConfiguration>? configs)
    {
        if (configs?.Any(config => config.IsClientSilenced) == true)
        {
            Interrupt("Android gives the app only silence, as when it isn't on the screen any more.");
        }
    }

    // Also of one that didn't start.
    public void Release()
    {
        _focus.Abandon();
        _recorder.Release();
        _background?.Stop();
    }

    private void OnError(object? sender, MediaRecorder.ErrorEventArgs e)
    {
        Interrupt($"Android's recorder failed ({e.What}).");
    }

    private void Interrupt(string reason)
    {
        if (End())
        {
            _logger.LogInformation("The watch ended a recording: {Reason}", reason);
            _interrupted();
        }
    }

    // False when it was over already. Whoever comes second waits here until the file is complete.
    private bool End()
    {
        lock (_lock)
        {
            if (_isOver)
            {
                return false;
            }

            _isOver = true;
            _recorder.Error -= OnError;
            _recorder.UnregisterAudioRecordingCallback(this);
            try
            {
                _recorder.Stop();
            }
            catch (Java.Lang.RuntimeException exception)
            {
                _logger.LogWarning(exception, "Android recorded nothing");
            }

            Release();
            return true;
        }
    }
}
