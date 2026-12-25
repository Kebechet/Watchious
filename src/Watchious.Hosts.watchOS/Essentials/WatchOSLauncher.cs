using Watchious.Essentials;

namespace Watchious.Hosts.watchOS.Essentials;

internal sealed class WatchOSLauncher : ILauncher
{
    public Task<bool> CanOpenAsync(Uri uri)
    {
        return Task.FromResult(Link.IsAppleWatchLink(uri));
    }

    // watchOS doesn't tell whether it opened the link.
    public Task<bool> OpenAsync(Uri uri)
    {
        if (!Link.IsAppleWatchLink(uri) && !Link.IsWebPage(uri))
        {
            return Task.FromResult(false);
        }

        WatchOSNative.LinkOpen(uri.AbsoluteUri);
        return Task.FromResult(true);
    }

    public Task<OpenOnPhoneResult> OpenOnPhoneAsync(Uri uri)
    {
        Link.ThrowIfNotForAppleWatch(uri);
        WatchOSNative.LinkOfferOnPhone(uri.AbsoluteUri);
        return Task.FromResult(OpenOnPhoneResult.Offered);
    }
}

internal sealed class WatchOSBrowser : IBrowser
{
    public Task<bool> OpenAsync(Uri uri)
    {
        Link.ThrowIfNoWebPage(uri);
        return Task.FromResult(false);
    }
}
