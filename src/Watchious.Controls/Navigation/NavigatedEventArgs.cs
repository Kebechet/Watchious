namespace Watchious.Navigation;

public sealed class NavigatedEventArgs(string previousRoute, string route) : EventArgs
{
    // The route of the page that was on top of the stack.
    public string PreviousRoute { get; } = previousRoute;

    // The route of the page that is on top now.
    public string Route { get; } = route;
}
