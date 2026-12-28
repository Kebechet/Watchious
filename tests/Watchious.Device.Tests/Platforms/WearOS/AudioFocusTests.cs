using Android.App;
using Android.Content;
using Android.Media;
using Watchious.Audio;
using Watchious.Essentials;
using Xunit;

namespace Watchious.DeviceTests;

public sealed class AudioFocusTests(IAudioManager audio, IFileSystem files) : IDisposable
{
    private readonly OtherApp _other = new();
    private IAudioPlayer? _beep;

    public void Dispose()
    {
        _beep?.Dispose();
        _other.Stop();
    }

    public async Task SoundThatPausesOthersIsPausedByThem()
    {
        // Arrange
        await PlayAsync(OtherAudio.Pauses);

        // Act
        _other.Play();

        // Assert
        await Eventually.IsTrueAsync(() => !_beep!.IsPlaying);
    }

    public async Task SoundThatLeavesOthersAlonePlaysOn()
    {
        // Arrange
        await PlayAsync(OtherAudio.KeepsPlaying);

        // Act
        _other.Play();
        await Task.Delay(500);

        // Assert
        Assert.True(_beep!.IsPlaying);
    }

    public async Task OtherAppsLearnWhenTheSoundHasEnded()
    {
        // Arrange
        _other.Play();
        await PlayAsync(OtherAudio.GetsQuieter);
        await Eventually.IsTrueAsync(() => _other.Changes.Contains(AudioFocus.LossTransientCanDuck));

        // Act
        _beep!.Stop();

        // Assert
        await Eventually.IsTrueAsync(() => _other.Changes.LastOrDefault() == AudioFocus.Gain);
    }

    private async Task PlayAsync(OtherAudio otherAudio)
    {
        await using var file = await files.OpenAppPackageFileAsync("beep.wav");
        _beep = audio.CreatePlayer(file, new AudioPlayerOptions { OtherAudio = otherAudio });
        _beep.Loop = true;
        _beep.Play();
    }

    // Android tells the listener that had the audio before, whichever app it belongs to. Nobody disposes it, as Android may still
    // call it afterwards.
    private sealed class OtherApp : Java.Lang.Object, AudioManager.IOnAudioFocusChangeListener
    {
        private readonly AudioManager _manager = (AudioManager)Application.Context.GetSystemService(Context.AudioService)!;
        private readonly AudioFocusRequestClass _request;

        public OtherApp()
        {
            _request = new AudioFocusRequestClass.Builder(AudioFocus.Gain).SetWillPauseWhenDucked(true)!.SetOnAudioFocusChangeListener(this)!.Build()!;
        }

        public System.Collections.Concurrent.ConcurrentQueue<AudioFocus> Changes { get; } = new();

        public void Play()
        {
            Assert.Equal(AudioFocusRequest.Granted, _manager.RequestAudioFocus(_request));
        }

        public void Stop()
        {
            _manager.AbandonAudioFocusRequest(_request);
        }

        public void OnAudioFocusChange(AudioFocus focusChange)
        {
            Changes.Enqueue(focusChange);
        }
    }
}
