using System.Collections.Concurrent;
using Watchious.Essentials;

namespace Watchious.Preview;

// Drawn by complications.js. A tap there opens the route as a link does.
internal sealed class SimulatedWatchFace(PreviewWatch watch) : ISimulatedWatchFace
{
    private readonly ConcurrentDictionary<string, object> _shown = new();

    public void Show(string complicationId, IReadOnlyList<string> types, string data)
    {
        var platform = watch.Platform == PreviewPlatform.watchOS ? "watchos" : "wearos";
        var message = new { complication = new { id = complicationId, platform, types, data } };
        _shown[complicationId] = message;
        watch.SendToPage(message);
    }

    // For a page that was opened after the app had shown them.
    public void ShowAgain()
    {
        foreach (var message in _shown.Values)
        {
            watch.SendToPage(message);
        }
    }
}
