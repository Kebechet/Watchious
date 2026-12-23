using Microsoft.Extensions.DependencyInjection;
using Watchious.Essentials;
using Watchious.Hosting;

namespace Watchious.Hosts.watchOS;

// Keeps the open pages for the next process: watchOS ends an app in the background without a word. SwiftUI's @SceneStorage
// would give them back only once the app has drawn its first page.
internal static class WatchOSSavedState
{
    private const string Key = "watchious_saved_state";

    private static WatchiousApp? _app;
    private static bool _wasOnScreen;

    public static void Restore(WatchiousApp app)
    {
        _app = app;
        var state = app.Services.GetRequiredService<IPreferences>().Get(Key, null);
        if (state is not null)
        {
            app.RestoreState(state);
        }
    }

    // After the app's own handlers, which may still set what a page keeps.
    public static void OnAppState(AppState state)
    {
        if (_app is null)
        {
            return;
        }

        var preferences = _app.Services.GetRequiredService<IPreferences>();
        // The first state comes with the app's screen, and is Inactive. Only now are the old pages used up: a process that
        // watchOS starts for a background task may end before the user opens the app. An app that crashes on the screen starts
        // without them the next time.
        if (state == AppState.Active || !_wasOnScreen)
        {
            _wasOnScreen = true;
            preferences.Remove(Key);
            return;
        }

        preferences.Set(Key, _app.SaveState());
    }
}
