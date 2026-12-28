using Android.Content;
using Android.Media;
using AndroidManager = Android.Media.AudioManager;

namespace Watchious.Audio.WearOS;

// Android's way to make other apps quieter or pause them: https://developer.android.com/media/optimize/audio-focus
// Nobody disposes it, as Android may still call it after Abandon, and calling a disposed object ends the app.
internal sealed class AudioFocus : Java.Lang.Object, AndroidManager.IOnAudioFocusChangeListener
{
    private readonly AndroidManager _manager = (AndroidManager)Android.App.Application.Context.GetSystemService(Context.AudioService)!;
    private readonly AudioFocusRequestClass? _request;
    private readonly Action _lost;

    // None leaves the other apps alone. The lost action comes on the main thread.
    public AudioFocus(AudioAttributes attributes, Android.Media.AudioFocus gain, Action lost)
    {
        _lost = lost;
        if (gain == Android.Media.AudioFocus.None)
        {
            return;
        }

        using var builder = new AudioFocusRequestClass.Builder(gain);
        _request = builder.SetAudioAttributes(attributes)!.SetOnAudioFocusChangeListener(this)!.Build();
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

    public void OnAudioFocusChange(Android.Media.AudioFocus focusChange)
    {
        // For LossTransientCanDuck Android makes the sound quieter by itself.
        if (focusChange is Android.Media.AudioFocus.Loss or Android.Media.AudioFocus.LossTransient)
        {
            _lost();
        }
    }
}
