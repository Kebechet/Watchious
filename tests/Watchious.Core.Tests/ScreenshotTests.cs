using Shouldly;
using SkiaSharp;
using Xunit;

namespace Watchious.Core.Tests;

public class ScreenshotTests
{
    [Theory]
    [InlineData(SKPngEncoderFilterFlags.None)]
    [InlineData(SKPngEncoderFilterFlags.Sub)]
    [InlineData(SKPngEncoderFilterFlags.Up)]
    [InlineData(SKPngEncoderFilterFlags.Avg)]
    [InlineData(SKPngEncoderFilterFlags.Paeth)]
    [InlineData(SKPngEncoderFilterFlags.AllFilters)]
    public void ToPng_OfAnOpaquePicture_HasTheSameColorsAndNoAlphaChannel(SKPngEncoderFilterFlags filters)
    {
        // Arrange
        using var picture = Draw((x, y) => new SKColor((byte)(x * 7), (byte)(y * 5), (byte)(x * y)));

        // Act
        var png = Screenshot.Read(Encode(picture, filters)).ToPng();

        // Assert
        using var result = SKBitmap.Decode(png);
        result.Pixels.ShouldBe(picture.Pixels);
        ColorTypeOf(png).ShouldBe(2);
    }

    [Fact]
    public void ToPng_OfAPictureWithoutAnAlphaChannel_IsTheSame()
    {
        // Arrange
        using var picture = Draw((x, y) => new SKColor((byte)(x * 3), (byte)(255 - y), 40));
        var withoutAlpha = Screenshot.Read(Encode(picture, SKPngEncoderFilterFlags.AllFilters)).ToPng();

        // Act
        var png = Screenshot.Read(withoutAlpha).ToPng();

        // Assert
        png.ShouldBe(withoutAlpha);
    }

    [Fact]
    public void ToPng_OfTransparentCorners_MakesThemBlack()
    {
        // Arrange
        using var picture = Draw((x, y) => x < 10 && y < 10 ? SKColors.Transparent : SKColors.Orange);

        // Act
        var png = Screenshot.Read(Encode(picture, SKPngEncoderFilterFlags.AllFilters)).ToPng();

        // Assert
        using var result = SKBitmap.Decode(png);
        result.GetPixel(0, 0).ShouldBe(SKColors.Black);
        result.GetPixel(20, 20).ShouldBe(SKColors.Orange);
    }

    [Fact]
    public void Read_OfWhatIsNoPicture_SaysWhatTheToolPrinted()
    {
        // Act
        var exception = Should.Throw<InvalidOperationException>(() => Screenshot.Read("screencap: no display\n"u8.ToArray()));

        // Assert
        exception.Message.ShouldBe("The watch gave no picture of its screen: screencap: no display");
    }

    [Fact]
    public async Task TakeAtRest_AfterAnAnimation_ReturnsItsEnd()
    {
        // Arrange
        var watch = new WatchOfPictures(seconds => seconds < 2 ? (byte)(seconds * 10) : (byte)200);

        // Act
        var screenshot = await watch.TakeAtRestAsync();

        // Assert
        screenshot.IsSameAs(PictureOf(200)).ShouldBeTrue();
        watch.Seconds.ShouldBeInRange(5, 6);
    }

    // The picture that a slow watch begins to take first can show the page before.
    [Fact]
    public async Task TakeAtRest_OnASlowWatch_WaitsForAnotherPicture()
    {
        // Arrange
        var watch = new WatchOfPictures(seconds => seconds < 1 ? (byte)1 : (byte)2) { SecondsForAPicture = 4 };

        // Act
        var screenshot = await watch.TakeAtRestAsync();

        // Assert
        screenshot.IsSameAs(PictureOf(2)).ShouldBeTrue();
    }

    [Fact]
    public async Task TakeAtRest_OfAScreenThatNeverRests_ReturnsTheLastPicture()
    {
        // Arrange
        var watch = new WatchOfPictures(seconds => (byte)seconds);

        // Act
        var screenshot = await watch.TakeAtRestAsync();

        // Assert
        screenshot.IsSameAs(PictureOf(15)).ShouldBeTrue();
        watch.Seconds.ShouldBeInRange(15, 16);
    }

    private static SKBitmap Draw(Func<int, int, SKColor> colorAt)
    {
        var picture = new SKBitmap(new SKImageInfo(40, 30, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        for (var y = 0; y < picture.Height; y++)
        {
            for (var x = 0; x < picture.Width; x++)
            {
                picture.SetPixel(x, y, colorAt(x, y));
            }
        }

        return picture;
    }

    // With an alpha channel, as the watches' tools write it.
    private static byte[] Encode(SKBitmap picture, SKPngEncoderFilterFlags filters)
    {
        using var pixels = picture.PeekPixels();
        using var data = pixels.Encode(new SKPngEncoderOptions(filters, 6))!;
        var png = data.ToArray();
        ColorTypeOf(png).ShouldBe(6);
        return png;
    }

    // The header's tenth byte: 2 is RGB, 6 is RGB with an alpha channel.
    private static int ColorTypeOf(byte[] png)
    {
        return png[25];
    }

    private static Screenshot PictureOf(byte red)
    {
        using var picture = Draw((_, _) => new SKColor(red, 0, 0));
        return Screenshot.Read(Encode(picture, SKPngEncoderFilterFlags.None));
    }

    // Its screen has another red at each time. The time goes on only while someone waits or takes a picture.
    private sealed class WatchOfPictures(Func<double, byte> redAt) : TimeProvider
    {
        private TimeSpan _now;

        public double SecondsForAPicture { get; init; } = 0.1;

        public double Seconds => _now.TotalSeconds;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public Task<Screenshot> TakeAtRestAsync()
        {
            return Screenshot.TakeAtRestAsync(TakeAsync, this, TestContext.Current.CancellationToken);
        }

        public override long GetTimestamp()
        {
            return _now.Ticks;
        }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            _now += dueTime;
            return TimeProvider.System.CreateTimer(callback, state, TimeSpan.Zero, period);
        }

        private Task<Screenshot> TakeAsync()
        {
            var picture = PictureOf(redAt(Seconds));
            _now += TimeSpan.FromSeconds(SecondsForAPicture);
            return Task.FromResult(picture);
        }
    }
}
