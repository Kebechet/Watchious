namespace Watchious.Essentials;

internal static class Link
{
    public static bool IsWebPage(Uri uri)
    {
        ThrowIfRelative(uri);
        return uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp;
    }

    // What watchOS opens in an app of its own: calls and messages.
    // https://developer.apple.com/documentation/watchkit/wkapplication/opensystemurl(_:)
    public static bool IsAppleWatchLink(Uri uri)
    {
        ThrowIfRelative(uri);
        return uri.Scheme is "tel" or "sms";
    }

    public static void ThrowIfRelative(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (!uri.IsAbsoluteUri)
        {
            throw new ArgumentException($"'{uri}' has no scheme such as https: or tel:. A page of the app opens with INavigation.", nameof(uri));
        }
    }

    public static void ThrowIfNoWebPage(Uri uri)
    {
        if (!IsWebPage(uri))
        {
            throw new ArgumentException($"'{uri}' is no web page: it must start with https: or http:. ILauncher opens other links.", nameof(uri));
        }
    }

    public static void ThrowIfNotForAppleWatch(Uri uri)
    {
        if (!IsWebPage(uri))
        {
            throw new FeatureNotSupportedException($"An Apple Watch can offer the iPhone only a web page, not '{uri}'.");
        }
    }
}
