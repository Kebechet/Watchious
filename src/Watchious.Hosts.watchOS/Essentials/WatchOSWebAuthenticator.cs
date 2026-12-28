using Watchious.Essentials;

namespace Watchious.Hosts.watchOS.Essentials;

// ASWebAuthenticationSession: the watch shows the page above the app.
internal sealed class WatchOSWebAuthenticator(IAppInfo app) : IWebAuthenticator
{
    private const int Closed = 0;
    private const int Answered = 1;

    // The watch shows one page at a time.
    private readonly SemaphoreSlim _oneAtATime = new(1, 1);

    public Uri GetCallbackUrl(Uri? appleUrl = null)
    {
        // A browser writes the scheme in lower case, and the server compares the address letter by letter.
        return appleUrl ?? new Uri($"{app.PackageName.ToLowerInvariant()}:/signed-in");
    }

    public async Task<WebAuthenticatorResult> AuthenticateAsync(WebAuthenticatorOptions options, CancellationToken cancellationToken = default)
    {
        Link.ThrowIfNoWebPage(options.Url);
        await _oneAtATime.WaitAsync(cancellationToken);
        try
        {
            var isEphemeral = options.PrefersEphemeralWebBrowserSession ? 1 : 0;
            var callback = options.CallbackUrl;
            var result = await WatchOSCallbacks.RunAsync(
                token => WatchOSNative.WebAuthenticationStart(options.Url.AbsoluteUri, callback.Scheme, callback.Host, callback.AbsolutePath, isEphemeral, token),
                WatchOSNative.WebAuthenticationStop,
                cancellationToken);
            var text = WatchOSNative.TakeString(WatchOSNative.WebAuthenticationAnswer());
            return result switch
            {
                Answered => new WebAuthenticatorResult(new Uri(text!)),
                Closed => throw new TaskCanceledException("The user closed the sign-in page."),
                _ => throw new InvalidOperationException($"The watch can't show the sign-in page: {text}"),
            };
        }
        finally
        {
            _oneAtATime.Release();
        }
    }
}
