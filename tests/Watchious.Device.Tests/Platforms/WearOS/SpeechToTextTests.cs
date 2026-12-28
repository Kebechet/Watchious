using System.Globalization;
using Android.Speech;
using Watchious.Essentials;
using Xunit;

namespace Watchious.DeviceTests;

public sealed class SpeechToTextTests(ISpeechToText speechToText) : IDisposable
{
    public void Dispose()
    {
        FakeVoiceInput.IsInstalled = true;
        FakeVoiceInput.Current?.Answer(null);
    }

    public async Task SpokenWordsComeBack()
    {
        // Act
        var listening = speechToText.ListenAsync("Your question", new CultureInfo("sk-SK"));
        var input = await OpenAsync();
        var intent = input.Intent!;
        input.Answer("How far is the moon?");
        var text = await listening;

        // Assert
        Assert.Equal("How far is the moon?", text);
        Assert.Equal("Your question", intent.GetStringExtra(RecognizerIntent.ExtraPrompt));
        Assert.Equal("sk-SK", intent.GetStringExtra(RecognizerIntent.ExtraLanguage));
        Assert.Equal(RecognizerIntent.LanguageModelFreeForm, intent.GetStringExtra(RecognizerIntent.ExtraLanguageModel));
    }

    public async Task WithoutALanguageTheWatchChoosesIt()
    {
        // Act
        var listening = speechToText.ListenAsync();
        var input = await OpenAsync();
        var intent = input.Intent!;
        input.Answer("Hi");
        await listening;

        // Assert
        Assert.False(intent.HasExtra(RecognizerIntent.ExtraLanguage));
        Assert.False(intent.HasExtra(RecognizerIntent.ExtraPrompt));
    }

    public async Task GoingBackGivesNoText()
    {
        // Act
        var listening = speechToText.ListenAsync();
        var input = await OpenAsync();
        input.Answer(null);

        // Assert
        Assert.Null(await listening);
    }

    public async Task CancellingClosesTheVoiceInput()
    {
        // Arrange
        using var cancellation = new CancellationTokenSource();
        var cancelled = speechToText.ListenAsync("First", cancellationToken: cancellation.Token);
        await OpenAsync();

        // Act
        await cancellation.CancelAsync();
        var listening = speechToText.ListenAsync("Second");
        await Eventually.IsTrueAsync(() => FakeVoiceInput.Current?.Intent?.GetStringExtra(RecognizerIntent.ExtraPrompt) == "Second");
        // The end of the first one has arrived by then.
        await Task.Delay(500);
        var isWaiting = !listening.IsCompleted;
        FakeVoiceInput.Current!.Answer("Hi");

        // Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled);
        Assert.True(isWaiting);
        Assert.Equal("Hi", await listening);
    }

    public async Task QuestionsWaitForEachOther()
    {
        // Act
        var first = speechToText.ListenAsync("First");
        var second = speechToText.ListenAsync("Second");
        var input = await OpenAsync();
        var firstPrompt = input.Intent!.GetStringExtra(RecognizerIntent.ExtraPrompt);
        input.Answer("One");
        await first;
        await Eventually.IsTrueAsync(() => FakeVoiceInput.Current is not null && FakeVoiceInput.Current != input);
        FakeVoiceInput.Current!.Answer("Two");

        // Assert
        Assert.Equal("First", firstPrompt);
        Assert.Equal("One", await first);
        Assert.Equal("Two", await second);
    }

    public async Task WatchWithoutAVoiceInput_Throws()
    {
        // Arrange
        FakeVoiceInput.IsInstalled = false;

        // Act
        var listening = speechToText.ListenAsync();

        // Assert
        await Assert.ThrowsAsync<FeatureNotSupportedException>(() => listening);
    }

    private static async Task<FakeVoiceInput> OpenAsync()
    {
        await Eventually.IsTrueAsync(() => FakeVoiceInput.Current is not null);
        return FakeVoiceInput.Current!;
    }
}
