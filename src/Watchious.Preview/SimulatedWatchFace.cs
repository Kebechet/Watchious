using System.Collections.Concurrent;
using Watchious.Essentials;

namespace Watchious.Preview;

// Drawn by glance.js, where a tap opens the route as a link does, and the toggles by simulation.js.
internal sealed class SimulatedWatchFace(PreviewWatch watch) : ISimulatedWatchFace
{
    private readonly ConcurrentDictionary<string, object> _shown = new();
    private Func<string, bool, Task>? _setToggle;

    private string Platform => watch.Platform == PreviewPlatform.watchOS ? "watchos" : "wearos";

    public void ShowComplication(string id, IReadOnlyList<string> types, string data)
    {
        Show($"complication {id}", new { complication = new { id, platform = Platform, types, data } });
    }

    public void ShowCard(string id, string data)
    {
        Show($"card {id}", new { card = new { id, platform = Platform, data } });
    }

    public void ShowToggle(string id, string data)
    {
        Show($"toggle {id}", new { toggle = new { id, data } });
    }

    public void ListenToToggles(Func<string, bool, Task> set)
    {
        _setToggle = set;
    }

    public Task SetToggleAsync(string id, bool isOn)
    {
        return _setToggle?.Invoke(id, isOn) ?? Task.CompletedTask;
    }

    // For a page that was opened after the app had shown them.
    public void ShowAgain()
    {
        foreach (var message in _shown.Values)
        {
            watch.SendToPage(message);
        }
    }

    private void Show(string key, object message)
    {
        _shown[key] = message;
        watch.SendToPage(message);
    }
}
