namespace Watchious.Navigation;

/// <summary>Opens the page that something outside the app asks for: a tapped notification, a running workout, a link.</summary>
/// <remarks>
/// By default the app goes back to its root page and puts that page on top of it; a page that is on top already stays as it is.
/// An app that wants something else, such as a sign-in first, registers its own:
/// <code>
/// builder.Services.AddSingleton&lt;ILaunchRouteHandler, SignInFirst&gt;();
/// </code>
/// The route is always one of the app's pages, but another app can send it, and its query string can fill any [Parameter] of
/// the page: check them like any other input.
/// </remarks>
public interface ILaunchRouteHandler
{
    /// <summary>Opens the page. Called under the app's lock, so it must not block the thread.</summary>
    /// <param name="route">The page's route, such as "/detail/7?isNew=true".</param>
    /// <returns>A task that ends once the page is open.</returns>
    Task OpenAsync(string route);
}

internal sealed class RootLaunchRouteHandler(NavigationService navigation) : ILaunchRouteHandler
{
    public Task OpenAsync(string route)
    {
        return navigation.OpenOnRootAsync(route);
    }
}
