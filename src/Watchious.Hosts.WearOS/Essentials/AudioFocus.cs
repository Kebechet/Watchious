using Android.Content;
using Android.Media;
using Watchious.Essentials;
using AndroidFocus = Android.Media.AudioFocus;
using AndroidManager = Android.Media.AudioManager;

// Watchious.Audio compiles this file too, under a name of its own: .NET for Android warns about two types of the same name.
#if WATCHIOUS_AUDIO
namespace Watchious.Audio.WearOS;
#else
namespace Watchious.Hosts.WearOS.Essentials;
#endif

// Android's way to make other apps quieter or pause them: https://developer.android.com/media/optimize/audio-focus
// Nobody disposes it, as Android may still call it after Abandon, and calling a disposed object ends the app.
internal sealed class AudioFocus : Java.Lang.Object, AndroidManager.IOnAudioFocusChangeListener
{
    private readonly AndroidManager _manager = (AndroidManager)Android.App.Application.Context.GetSystemService(Context.AudioService)!;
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
