namespace Watchious.Essentials;

// Siri and the Shortcuts app beside the preview's watch, for Watchious.AppIntents. Nobody registers one on a real watch.
internal interface ISimulatedShortcuts
{
    // The page runs one of them with the function.
    void Show(IReadOnlyList<string> ids, Func<string, Task<SimulatedShortcutAnswer>> perform);
}

// What Siri says, the page that the app opens, and what went wrong.
internal sealed record SimulatedShortcutAnswer(string? Dialog, string? Route, string? Error);
