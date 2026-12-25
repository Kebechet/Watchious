namespace Watchious.Navigation;

// The route in what a host received: a route itself ("/detail/7"), or a link. A web link names the page in its path
// (https://example.com/detail/7), one with the app's own scheme in all that follows it (myapp://detail/7).
internal static class LaunchRoute
{
    public static string? Parse(string routeOrLink)
    {
        if (routeOrLink.StartsWith('/'))
        {
            // Another app doesn't get to replace the whole stack ("//home", see RouteChange).
            return "/" + routeOrLink.TrimStart('/');
        }

        if (!Uri.TryCreate(routeOrLink, UriKind.Absolute, out var link))
        {
            return null;
        }

        if (link.Scheme == Uri.UriSchemeHttp || link.Scheme == Uri.UriSchemeHttps)
        {
            return "/" + link.PathAndQuery.TrimStart('/');
        }

        // Not from the Uri, which lowercases the part it takes for a host name.
        return "/" + routeOrLink[(link.Scheme.Length + 1)..].TrimStart('/');
    }
}
