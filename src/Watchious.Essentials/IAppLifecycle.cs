namespace Watchious.Essentials;

/// <summary>
/// Whether the app is on screen and in use: SwiftUI's scene phase on watchOS, the activity's state on Wear OS. Lowering the
/// wrist makes a watchOS app Inactive, while a Wear OS app in ambient mode stays Active: IAmbientMode tells on both when the
/// screen is dimmed.
/// </summary>
/// <remarks>
/// StateChanged is raised on the platform's thread; a page updates itself through InvokeAsync.
/// </remarks>
public interface IAppLifecycle
{
    /// <summary>Whether the app is in use now.</summary>
    AppState State { get; }

    /// <summary>The app was opened, left, or covered by something else.</summary>
    event EventHandler<AppStateChangedEventArgs>? StateChanged;
}

/// <summary>Whether the app is on the screen and in use.</summary>
public enum AppState
{
    /// <summary>On screen and in use.</summary>
    Active,

    /// <summary>On screen but not in use: the wrist is lowered (watchOS), or another window covers the app.</summary>
    Inactive,

    /// <summary>Not on screen. A running workout keeps the app running here.</summary>
    Background,
}

/// <summary>What IAppLifecycle.StateChanged tells.</summary>
/// <param name="state">The new state.</param>
public sealed class AppStateChangedEventArgs(AppState state) : EventArgs
{
    /// <summary>The new state.</summary>
    public AppState State { get; } = state;
}
