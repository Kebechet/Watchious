using Android.Content;
using Android.Media;
using Watchious.Essentials;
using AndroidFocus = Android.Media.AudioFocus;

namespace Watchious.Hosts.WearOS.Essentials;

// Android's way to make other apps quieter or pause them: https://developer.android.com/media/optimize/audio-focus
// Nobody disposes it, as Android may still call it after Abandon, and calling a disposed object ends the app.
// Watchious.Audio compiles this file too.
internal sealed class AudioFocus : Java.Lang.Object, AudioManager.IOnAudioFocusChangeListener
{
    private readonly AudioManager _manager = (AudioManager)Android.App.Application.Context.GetSystemService(Context.AudioService)!;
    private readonly AudioFocusRequestClass? _request;
    private readonly Action? _lost;

    // None leaves the other apps alone. The lost action comes on the main thread.
    public AudioFocus(AudioAttributes attributes, AndroidFocus gain, Action? lost = null)
    {
        _lost = lost;
        if (gain == AndroidFocus.None)
        {
            return;
        }

        using var builder = new AudioFocusRequestClass.Builder(gain);
        _request = builder.SetAudioAttributes(attributes)!.SetOnAudioFocusChangeListener(this)!.Build();
    }

    public static AndroidFocus GetGain(OtherAudio otherAudio)
    {
        return otherAudio switch
        {
            OtherAudio.GetsQuieter => AndroidFocus.GainTransientMayDuck,
            OtherAudio.Pauses => AndroidFocus.GainTransient,
            _ => AndroidFocus.None,
        };
    }

    public void Request()
    {
        if (_request is not null)
        {
            _manager.RequestAudioFocus(_request);
        }
    }

    public void Abandon()
    {
        if (_request is not null)
        {
            _manager.AbandonAudioFocusRequest(_request);
        }
    }

    public void OnAudioFocusChange(AndroidFocus focusChange)
    {
        // For LossTransientCanDuck Android makes the sound quieter by itself.
        if (focusChange is AndroidFocus.Loss or AndroidFocus.LossTransient)
        {
            _lost?.Invoke();
        }
    }
}
