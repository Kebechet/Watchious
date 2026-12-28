using Android.Media;
using Android.Provider;
using Android.Speech.Tts;
using Watchious.Essentials;
using Xunit;

namespace Watchious.DeviceTests;

public sealed class TextToSpeechTests : IDisposable
{
    private readonly ITextToSpeech _textToSpeech;
    private readonly OtherApp _music = new();

    public TextToSpeechTests(ITextToSpeech textToSpeech)
    {
        _textToSpeech = textToSpeech;
        FakeSpeechEngine.Duration = TimeSpan.FromMilliseconds(100);
        FakeSpeechEngine.TakeSpokenTexts();
    }

    public void Dispose()
    {
        _music.Stop();
    }

    // The first of these tests, as the others speak.
    public async Task EngineStartsWithoutAText()
    {
        await Eventually.IsTrueAsync(() => FakeSpeechEngine.IsStarted);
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

    public async Task RateAndPitchAreTheOnesOfTheOptions()
    {
        // Act
        await _textToSpeech.SpeakAsync("Hello", new SpeechOptions { Rate = 1.5f, Pitch = 0.5f });

        // Assert
        Assert.Equal((150, 50), FakeSpeechEngine.Voice);
    }

    public async Task WithoutARateTheUsersOneCounts()
    {
        // Arrange: run-device-tests.py changes the watch's setting.
        var settings = Android.App.Application.Context.ContentResolver;
        var rate = Settings.Secure.GetInt(settings, Settings.Secure.TtsDefaultRate, 100);
        Assert.NotEqual(100, rate);
        await _textToSpeech.SpeakAsync("Fast", new SpeechOptions { Rate = 2 });

        // Act
        await _textToSpeech.SpeakAsync("Hello");

        // Assert
        Assert.Equal((rate, 100), FakeSpeechEngine.Voice);
    }

    public async Task MusicIsQuieterUntilTheLastWord()
    {
        // Arrange
        _music.Play();
        FakeSpeechEngine.Duration = TimeSpan.FromSeconds(1);

        // Act
        var speaking = _textToSpeech.SpeakAsync("Turn left");

        // Assert
        await Eventually.IsTrueAsync(() => _music.Changes.Contains(AudioFocus.LossTransientCanDuck));
        Assert.False(speaking.IsCompleted);
        await speaking;
        await Eventually.IsTrueAsync(() => _music.Changes.LastOrDefault() == AudioFocus.Gain);
        Assert.Equal(2, _music.Changes.Count);
    }

    public async Task MusicPausesWhenTheAppWantsThat()
    {
        // Arrange
        _music.Play();

        // Act
        await _textToSpeech.SpeakAsync("Turn left", new SpeechOptions { OtherAudio = OtherAudio.Pauses });

        // Assert
        await Eventually.IsTrueAsync(() => _music.Changes.LastOrDefault() == AudioFocus.Gain);
        Assert.Contains(AudioFocus.LossTransient, _music.Changes);
    }

    public async Task MusicKeepsPlayingWhenTheAppWantsThat()
    {
        // Arrange
        _music.Play();

        // Act
        await _textToSpeech.SpeakAsync("Turn left", new SpeechOptions { OtherAudio = OtherAudio.KeepsPlaying });
        await Task.Delay(500);

        // Assert
        Assert.Empty(_music.Changes);
    }

    public async Task MusicIsBackAfterATextThatFails()
    {
        // Arrange
        _music.Play();
        var options = new SpeechOptions { Locale = new Watchious.Essentials.Locale("zxx", null, "None", "zxx") };

        // Act
        var speaking = _textToSpeech.SpeakAsync("Hello", options);

        // Assert
        await Assert.ThrowsAsync<FeatureNotSupportedException>(() => speaking);
        await Eventually.IsTrueAsync(() => _music.Changes.LastOrDefault() == AudioFocus.Gain);
    }

    private static string CreateText(int sentences)
    {
        return string.Join(" ", Enumerable.Range(1, sentences).Select(number => $"This is sentence number {number}."));
    }
}
