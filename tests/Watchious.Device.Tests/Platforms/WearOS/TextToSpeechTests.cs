using Android.Speech.Tts;
using Watchious.Essentials;
using Xunit;

namespace Watchious.DeviceTests;

public class TextToSpeechTests
{
    private readonly ITextToSpeech _textToSpeech;

    public TextToSpeechTests(ITextToSpeech textToSpeech)
    {
        _textToSpeech = textToSpeech;
        FakeSpeechEngine.Duration = TimeSpan.FromMilliseconds(100);
        FakeSpeechEngine.TakeSpokenTexts();
    }

    public async Task LongTextIsSpokenInParts()
    {
        // Arrange
        var text = CreateText(sentences: 300);
        Assert.True(text.Length > 2 * TextToSpeech.MaxSpeechInputLength);

        // Act
        await _textToSpeech.SpeakAsync(text);

        // Assert
        var spoken = FakeSpeechEngine.TakeSpokenTexts();
        Assert.All(spoken, part => Assert.InRange(part.Length, 1, TextToSpeech.MaxSpeechInputLength));
        Assert.Equal(text, string.Join(" ", spoken));
    }

    public async Task TextsDoNotGetIntoEachOther()
    {
        // Arrange
        var first = CreateText(sentences: 200);
        var second = CreateText(sentences: 250);

        // Act
        await Task.WhenAll(Task.Run(() => _textToSpeech.SpeakAsync(first)), Task.Run(() => _textToSpeech.SpeakAsync(second)));

        // Assert
        var spoken = string.Join(" ", FakeSpeechEngine.TakeSpokenTexts());
        Assert.True(spoken == $"{first} {second}" || spoken == $"{second} {first}", spoken);
    }

    public async Task CancelStopsAllParts()
    {
        // Arrange
        FakeSpeechEngine.Duration = TimeSpan.FromSeconds(3);
        using var cancel = new CancellationTokenSource();
        var speaking = _textToSpeech.SpeakAsync(CreateText(sentences: 300), cancelToken: cancel.Token);
        await Task.Delay(TimeSpan.FromSeconds(1));

        // Act
        await cancel.CancelAsync();

        // Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => speaking);
        await Task.Delay(TimeSpan.FromSeconds(4));
        Assert.Single(FakeSpeechEngine.TakeSpokenTexts());
        await _textToSpeech.SpeakAsync("Next");
        Assert.Equal(["Next"], FakeSpeechEngine.TakeSpokenTexts());
    }

    public async Task LanguageThatTheEngineLacksThrows()
    {
        // Arrange
        var options = new SpeechOptions { Locale = new Locale("zxx", null, "None", "zxx") };

        // Act
        var speaking = _textToSpeech.SpeakAsync("Hello", options);

        // Assert
        await Assert.ThrowsAsync<FeatureNotSupportedException>(() => speaking);
        Assert.Empty(FakeSpeechEngine.TakeSpokenTexts());
    }

    private static string CreateText(int sentences)
    {
        return string.Join(" ", Enumerable.Range(1, sentences).Select(number => $"This is sentence number {number}."));
    }
}
