using Android.App;
using Android.Media;
using Android.Speech.Tts;

namespace Watchious.DeviceTests;

// A speech engine of the test app's own, as no emulator has one: run-device-tests.py makes it the watch's. It says silence.
[Service(Exported = true)]
[IntentFilter([TextToSpeech.Engine.IntentActionTtsService], Categories = [Android.Content.Intent.CategoryDefault])]
public class FakeSpeechEngine : TextToSpeechService
{
    private const int SampleRate = 16_000;

    private static readonly Lock Lock = new();
    private static readonly List<string> Texts = [];

    private volatile bool _isStopped;

    // How long each text takes.
    public static TimeSpan Duration { get; set; }

    public static string[] TakeSpokenTexts()
    {
        lock (Lock)
        {
            string[] texts = [.. Texts];
            Texts.Clear();
            return texts;
        }
    }

    protected override int OnIsLanguageAvailable(string? lang, string? country, string? variant)
    {
        return (int)(lang == "zxx" ? LanguageAvailableResult.NotSupported : LanguageAvailableResult.CountryAvailable);
    }

    protected override int OnLoadLanguage(string? lang, string? country, string? variant)
    {
        return OnIsLanguageAvailable(lang, country, variant);
    }

    protected override string[] OnGetLanguage()
    {
        return ["eng", "USA", ""];
    }

    protected override void OnStop()
    {
        _isStopped = true;
    }

    protected override void OnSynthesizeText(SynthesisRequest? request, ISynthesisCallback? callback)
    {
        _isStopped = false;
        lock (Lock)
        {
            Texts.Add(request!.CharSequenceText!);
        }

        callback!.Start(SampleRate, Encoding.Pcm16bit, 1);
        var silence = new byte[callback.MaxBufferSize];
        var bytes = (int)(Duration.TotalSeconds * SampleRate) * 2;
        for (var written = 0; written < bytes && !_isStopped; written += silence.Length)
        {
            callback.AudioAvailable(silence, 0, silence.Length);
        }

        callback.Done();
    }
}
