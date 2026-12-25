namespace Watchious.Navigation;

// Opens the page that something outside the app asks for: a tapped notification, a running workout, a link. By default the
// app goes back to its root page and puts that page on top of it; a page that is on top already stays as it is. An app
// that wants something else, such as a sign-in first, registers its own:
//     builder.Services.AddSingleton<ILaunchRouteHandler, SignInFirst>();
// The route is always one of the app's pages, but another app can send it, and its query string can fill any [Parameter] of the
// page: check them like any other input.
public interface ILaunchRouteHandler
{
    Task OpenAsync(string route);
}

internal sealed class RootLaunchRouteHandler(NavigationService navigation) : ILaunchRouteHandler
{
    public Task OpenAsync(string route)
    {
        return navigation.OpenOnRootAsync(route);
    }
}
