using Android.App;
using Android.Content;
using Android.OS;
using Android.Speech;

namespace Watchious.DeviceTests;

// Stands in for the watch's own voice input, which waits for a voice. MainActivity opens it instead.
[Activity(Theme = "@android:style/Theme.DeviceDefault.NoActionBar")]
internal sealed class FakeVoiceInput : Activity
{
    private static volatile FakeVoiceInput? _current;

    // Whether the watch has a voice input.
    public static bool IsInstalled { get; set; } = true;

    // The one that is on the screen now.
    public static FakeVoiceInput? Current => _current;

    public static void Replace(Intent intent)
    {
        if (IsInstalled)
        {
            intent.SetClass(Application.Context, typeof(FakeVoiceInput));
        }
        else
        {
            intent.SetClassName(Application.Context, "com.kebechet.watchious.devicetests.NoSuchActivity");
        }
    }

    // What the user says, or null when the user goes back.
    public void Answer(string? text)
    {
        RunOnUiThread(() =>
        {
            if (text is not null)
            {
                SetResult(Result.Ok, new Intent().PutStringArrayListExtra(RecognizerIntent.ExtraResults, [text, "something like it"]));
            }

            Finish();
        });
    }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        _current = this;
    }

    // Android destroys it only some time after it has closed.
    protected override void OnPause()
    {
        if (IsFinishing)
        {
            _current = null;
        }

        base.OnPause();
    }
}
