using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Essentials;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

public class SpeechOptionsTests
{
    [Theory]
    [InlineData(0f, 0f, 0.1f)]
    [InlineData(2f, 1f, 2f)]
    [InlineData(null, null, null)]
    public void Validate_WithinTheRanges_IsFine(float? pitch, float? volume, float? rate)
    {
        // Arrange
        var options = new SpeechOptions { Pitch = pitch, Volume = volume, Rate = rate };

        // Act
        var validate = options.Validate;

        // Assert
        validate.ShouldNotThrow();
    }

    [Theory]
    [InlineData(-0.1f, null, null, "Pitch goes from 0 to 2.")]
    [InlineData(2.1f, null, null, "Pitch goes from 0 to 2.")]
    [InlineData(null, -0.1f, null, "Volume goes from 0 to 1.")]
    [InlineData(null, 1.1f, null, "Volume goes from 0 to 1.")]
    [InlineData(null, null, 0.05f, "Rate goes from 0.1 to 2.")]
    [InlineData(null, null, 2.1f, "Rate goes from 0.1 to 2.")]
    [InlineData(null, null, float.NaN, "Rate goes from 0.1 to 2.")]
    public void Validate_OutsideOfARange_SaysTheRange(float? pitch, float? volume, float? rate, string expected)
    {
        // Arrange
        var options = new SpeechOptions { Pitch = pitch, Volume = volume, Rate = rate };

        // Act
        var validate = options.Validate;

        // Assert
        validate.ShouldThrow<ArgumentOutOfRangeException>().Message.ShouldStartWith(expected);
    }

    [Fact]
    public void OtherAudio_GetsQuieterByDefault()
    {
        // Act
        var options = new SpeechOptions();

        // Assert
        options.OtherAudio.ShouldBe(OtherAudio.GetsQuieter);
    }

    [Fact]
    public async Task SpeakAsync_InThePreview_ChecksTheOptionsToo()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp);
        var speech = watch.Services.GetRequiredService<ITextToSpeech>();

        // Act
        var speak = () => speech.SpeakAsync("Hello", new SpeechOptions { Rate = 3 }, TestContext.Current.CancellationToken);

        // Assert
        await Should.ThrowAsync<ArgumentOutOfRangeException>(speak);
    }
}
