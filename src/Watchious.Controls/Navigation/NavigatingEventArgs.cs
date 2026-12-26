namespace Watchious.Navigation;

/// <summary>What INavigation.Navigating tells, and the way to stop it.</summary>
public sealed class NavigatingEventArgs(string currentRoute, string targetRoute) : EventArgs
{
    /// <summary>The route of the page that is on top of the stack.</summary>
    public string CurrentRoute { get; } = currentRoute;

    /// <summary>The route of the page that would be on top: the one to open, or the one to go back to.</summary>
    public string TargetRoute { get; } = targetRoute;

    /// <summary>Whether a handler has called Cancel.</summary>
    public bool IsCancelled { get; private set; }

    /// <summary>Keeps the page that is on top.</summary>
    public void Cancel()
    {
        IsCancelled = true;
    }
}
