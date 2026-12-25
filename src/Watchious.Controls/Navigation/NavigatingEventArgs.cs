namespace Watchious.Navigation;

public sealed class NavigatingEventArgs(string currentRoute, string targetRoute) : EventArgs
{
    // The route of the page that is on top of the stack.
    public string CurrentRoute { get; } = currentRoute;

    // The route of the page that would be on top: the one to open, or the one to go back to.
    public string TargetRoute { get; } = targetRoute;

    public bool IsCancelled { get; private set; }

    public void Cancel()
    {
        IsCancelled = true;
    }
}
