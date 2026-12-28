using Watchious.Media;
using Xunit;

namespace Watchious.DeviceTests;

// Without Play: the watch would cover the tests with its question for headphones.
public sealed class MediaTests(IMediaPlayer media) : IDisposable
{
    private int _changes;

    public void Dispose()
    {
        media.PositionChanged -= OnPositionChanged;
        media.SetQueue([]);
    }

    public async Task WatchTakesTheQueue()
    {
        // Arrange
        var beep = MediaSource.FromResource("beep.wav");
        media.SetQueue([new MediaItem(beep) { Title = "One", Artwork = MediaSource.FromUri("https://example.com/one.png") }, new MediaItem(beep)]);
        media.PositionChanged += OnPositionChanged;

        // Act
        media.SkipToNext();
        media.SeekTo(TimeSpan.FromSeconds(0.25));

        // Assert
        // Two are the app's own, and the others the watch's.
        await Eventually.IsTrueAsync(() => Volatile.Read(ref _changes) >= 4);
        Assert.Equal(1, media.CurrentIndex);
        Assert.Equal(TimeSpan.FromSeconds(0.25), media.Position);
        Assert.Equal(MediaPlayerState.Stopped, media.CurrentState);
    }

    private void OnPositionChanged(object? sender, EventArgs e)
    {
        Interlocked.Increment(ref _changes);
    }
}
