using Watchious.Essentials;

namespace Watchious.Preview;

// Drawn by simulation.js: a button for each of the app's intents, and what Siri says after it.
internal sealed class SimulatedShortcuts(PreviewWatch watch) : ISimulatedShortcuts
{
    private IReadOnlyList<string> _ids = [];
    private Func<string, Task<SimulatedShortcutAnswer>>? _perform;

    public void Show(IReadOnlyList<string> ids, Func<string, Task<SimulatedShortcutAnswer>> perform)
    {
        _ids = ids;
        _perform = perform;
        ShowAgain();
    }

    // For a page that was opened after the app had started.
    public void ShowAgain()
    {
        if (_ids.Count > 0)
        {
            watch.SendToPage(new { appIntents = _ids });
        }
    }

    public async Task PerformAsync(string id)
    {
        if (_perform is null)
        {
            return;
        }

        var answer = await _perform(id);
        watch.SendToPage(new { appIntentAnswer = new { dialog = answer.Dialog, route = answer.Route, error = answer.Error } });
    }
}
