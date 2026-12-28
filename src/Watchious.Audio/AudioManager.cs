using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Audio;

internal sealed class AudioManager(
    IAudioBackend backend, IPermissions permissions, IFileSystem files, IAppLifecycle lifecycle, WatchEvents events, ILogger<AudioManager> logger) : IAudioManager
{
    public AudioPlayerOptions DefaultPlayerOptions { get; set; } = new();

    public AudioRecorderOptions DefaultRecorderOptions { get; set; } = new();

    public IAudioPlayer CreatePlayer(Stream audioStream, AudioPlayerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(audioStream);
        using var content = new MemoryStream();
        audioStream.CopyTo(content);
        if (content.Length == 0)
        {
            throw new FailedToLoadAudioException("There is no sound in the stream.");
        }

        return Open(new AudioContent(content.ToArray(), null), options);
    }

    public Task<IAudioPlayer> CreatePlayerFromFileAsync(string filePath, AudioPlayerOptions? options = null)
    {
        RequireFullPath(filePath);
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("There is no such sound.", filePath);
        }

        return Task.Run(() => Open(new AudioContent(null, filePath), options));
    }

    public IAudioRecorder CreateRecorder(AudioRecorderOptions? options = null)
    {
        return new AudioRecorder(backend, permissions, files, lifecycle, events, options ?? DefaultRecorderOptions);
    }

    public static void RequireFullPath(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!Path.IsPathFullyQualified(filePath))
        {
            throw new ArgumentException($"'{filePath}' isn't a full path. A file of the app's Resources/Raw folder opens with IFileSystem.OpenAppPackageFileAsync.", nameof(filePath));
        }
    }

    private IAudioPlayer Open(AudioContent content, AudioPlayerOptions? options)
    {
        var player = new AudioPlayer(events, logger);
        player.Begin(backend.Open(content, (options ?? DefaultPlayerOptions).OtherAudio, player));
        return player;
    }
}
