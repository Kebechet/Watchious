using System.Text.Json;
using Watchious.Essentials;

namespace Watchious.Preview;

// The watch that a live host runs on, for what the app has it do. Each call is a message {"call": "haptics.play", "arguments": {...}}
// to the live host (WatchiousLive.cs), which does it with the watch's own API: LiveWatch.kt and LiveWatch.swift.
internal sealed class LiveWatch
{
    // As JSON.
    public event Action<byte[]>? Called;

    // Wear OS has no effect for a meaning, so it gets the vibration too.
    public void PlayHaptic(HapticFeedback feedback)
    {
        var pattern = HapticPattern.Of(feedback);
        Call("haptics.play", new
        {
            feedback = (int)feedback,
            steps = pattern.Steps.Select(step => new { primitive = (int)step.Primitive, delay = step.Delay }),
            rhythm = pattern.Rhythm,
        });
    }

    public void Vibrate(TimeSpan duration)
    {
        Call("vibration.start", new { milliseconds = (long)duration.TotalMilliseconds });
    }

    public void StopVibrating()
    {
        Call("vibration.stop");
    }

    public void KeepScreenOn(bool isOn)
    {
        Call("screen.keepOn", new { isOn });
    }

    // From now on the app needs to know when the screen dims. Wear OS 5 and older leave an app there that doesn't ask.
    public void ObserveAmbient()
    {
        Call("ambient.observe");
    }

    public void Announce(string text)
    {
        Call("screenReader.announce", new { text });
    }

    private void Call(string api, object? arguments = null)
    {
        Called?.Invoke(JsonSerializer.SerializeToUtf8Bytes(new { call = api, arguments }));
    }
}
