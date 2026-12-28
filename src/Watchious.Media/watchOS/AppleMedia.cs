using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace Watchious.Media;

// AVQueuePlayer and the Now Playing framework through the SwiftUI host (watchOS/Media.swift).
internal sealed partial class AppleMedia(ILogger logger) : IMediaBackend
{
    // The registered instance, which the native callbacks (static by nature) reach. The service is a singleton.
    private static AppleMedia? _current;

    private IMediaListener? _listener;

    // The numbers are in Media.swift too.
    private enum Event
    {
        Ended = 0,
        Failed = 1,
        Refused = 2,
    }

    public unsafe void Start(IMediaListener listener)
    {
        _listener = listener;
        _current = this;
        Start(&OnChanged, &OnEvent);
    }

    public void SetQueue(int request, IReadOnlyList<MediaItem> items, int index, TimeSpan position)
    {
        SetQueue(request, Write(items), index, position.TotalSeconds);
    }

    public void Play()
    {
        PlayMedia();
    }

    public void Pause()
    {
        PauseMedia();
    }

    public void Stop()
    {
        StopMedia();
    }

    public void SeekTo(int request, int index, TimeSpan position)
    {
        Seek(request, index, position.TotalSeconds);
    }

    public void Apply(MediaSettings settings)
    {
        Apply((float)settings.Speed, settings.IsLooping ? 1 : 0, settings.SkipInterval?.TotalSeconds ?? 0);
    }

    public void Release()
    {
        StopMedia();
    }

    internal static string Write(IReadOnlyList<MediaItem> items)
    {
        return JsonSerializer.Serialize(
            [.. items.Select(item => new AppleMediaItem(GetAddress(item.Source), item.Title, item.Artist, item.Artwork is null ? null : GetAddress(item.Artwork)))],
            AppleMediaJson.Default.AppleMediaItemArray);
    }

    // A file of the app has only its path in the app.
    private static string GetAddress(MediaSource source)
    {
        return source.Kind == MediaSourceKind.File ? new Uri(source.Value).AbsoluteUri : source.Value;
    }

    // The native callbacks must not let exceptions escape into Swift.
    [UnmanagedCallersOnly]
    private static void OnChanged(int request, int state, int index, double position, double duration)
    {
        try
        {
            _current?._listener?.OnChanged(request, new MediaReading(
                (MediaPlayerState)state, index, TimeSpan.FromSeconds(position), duration < 0 ? null : TimeSpan.FromSeconds(duration)));
        }
        catch (Exception exception)
        {
            _current?.Report(exception);
        }
    }

    [UnmanagedCallersOnly]
    private static unsafe void OnEvent(int request, int happened, byte* reason)
    {
        try
        {
            var text = Marshal.PtrToStringUTF8((nint)reason) ?? "";
            switch ((Event)happened)
            {
                case Event.Ended:
                    _current?._listener?.OnEnded(request);
                    break;
                case Event.Failed:
                    _current?._listener?.OnFailed(request, text);
                    break;
                case Event.Refused:
                    _current?._listener?.OnRefused(request, text);
                    break;
            }
        }
        catch (Exception exception)
        {
            _current?.Report(exception);
        }
    }

    private void Report(Exception exception)
    {
        logger.LogError(exception, "A media callback threw.");
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_media_start")]
    private static unsafe partial void Start(
        delegate* unmanaged<int, int, int, double, double, void> onChanged, delegate* unmanaged<int, int, byte*, void> onEvent);

    [LibraryImport("__Internal", EntryPoint = "watchious_media_set_queue", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void SetQueue(int request, string items, int index, double position);

    [LibraryImport("__Internal", EntryPoint = "watchious_media_play")]
    private static partial void PlayMedia();

    [LibraryImport("__Internal", EntryPoint = "watchious_media_pause")]
    private static partial void PauseMedia();

    [LibraryImport("__Internal", EntryPoint = "watchious_media_stop")]
    private static partial void StopMedia();

    [LibraryImport("__Internal", EntryPoint = "watchious_media_seek")]
    private static partial void Seek(int request, int index, double position);

    [LibraryImport("__Internal", EntryPoint = "watchious_media_apply")]
    private static partial void Apply(float speed, int isLooping, double skipInterval);
}

// As WatchiousMediaItem in Media.swift.
internal sealed record AppleMediaItem(string Source, string? Title, string? Artist, string? Artwork);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(AppleMediaItem[]))]
internal sealed partial class AppleMediaJson : JsonSerializerContext;
