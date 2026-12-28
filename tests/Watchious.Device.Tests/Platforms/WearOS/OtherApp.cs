using System.Collections.Concurrent;
using Android.App;
using Android.Content;
using Android.Media;
using Xunit;

namespace Watchious.DeviceTests;

// Stands for another app's music: Android tells the listener that had the audio before, whichever app it belongs to. Nobody disposes it,
// as Android may still call it afterwards.
internal sealed class OtherApp : Java.Lang.Object, AudioManager.IOnAudioFocusChangeListener
{
    private readonly AudioManager _manager = (AudioManager)Application.Context.GetSystemService(Context.AudioService)!;
    private readonly AudioFocusRequestClass _request;

    public OtherApp()
    {
        _request = new AudioFocusRequestClass.Builder(AudioFocus.Gain).SetWillPauseWhenDucked(true)!.SetOnAudioFocusChangeListener(this)!.Build()!;
    }

    public ConcurrentQueue<AudioFocus> Changes { get; } = new();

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
