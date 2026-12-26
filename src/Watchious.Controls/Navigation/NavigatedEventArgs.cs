namespace Watchious.Navigation;

/// <summary>What INavigation.Navigated tells.</summary>
public sealed class NavigatedEventArgs(string previousRoute, string route) : EventArgs
{
    /// <summary>The route of the page that was on top of the stack.</summary>
    public string PreviousRoute { get; } = previousRoute;

    /// <summary>The route of the page that is on top now.</summary>
    public string Route { get; } = route;
}
