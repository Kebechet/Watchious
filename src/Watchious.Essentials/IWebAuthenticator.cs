namespace Watchious.Essentials;

/// <summary>MAUI Essentials' IWebAuthenticator: the user signs in on a web page, and the server's answer comes back to the app.</summary>
/// <remarks>
/// <code>
/// var callback = WebAuthenticator.GetCallbackUrl();   // allow it at the server
/// var answer = await WebAuthenticator.AuthenticateAsync(page, callback, stop.Token);
/// var code = answer.Get("code");
/// </code>
/// IOAuthSignIn.SignInWithBrowserAsync does the whole sign-in with it, also the exchange of the code for tokens. An Apple Watch shows
/// the page itself. Wear OS opens it in the phone's browser, and takes only OAuth's authorization code with PKCE.
/// </remarks>
public interface IWebAuthenticator
{
    /// <summary>The address where the server has to send the user back. It must be allowed at the server.</summary>
    /// <remarks>
    /// Wear OS: always https://wear.googleapis.com/3p_auth/&lt;application id&gt; (https://wear.googleapis-cn.com/… in China). In
    /// the preview and live mode: http://localhost:5291/signed-in, as the computer's browser shows the page there.
    /// </remarks>
    /// <param name="appleUrl">
    /// The address on an Apple Watch, for a server that wants one of its own. Null: &lt;bundle id&gt;:/signed-in, which needs no entry
    /// in the project.
    /// </param>
    /// <returns>The address for this watch.</returns>
    Uri GetCallbackUrl(Uri? appleUrl = null);

    /// <summary>Shows the page and waits until the server sends the user back.</summary>
    /// <remarks>
    /// ⚠️ On Wear OS nothing tells that the user has closed the phone's browser, so show a button that cancels.
    /// </remarks>
    /// <param name="options">The page and where it ends.</param>
    /// <param name="cancellationToken">Stops waiting. An Apple Watch closes the page then.</param>
    /// <returns>What the server sent along.</returns>
    /// <exception cref="TaskCanceledException">The user closed the page, or the app cancelled.</exception>
    /// <exception cref="PhoneUnavailableException">Wear OS: no phone is near.</exception>
    /// <exception cref="FeatureNotSupportedException">Wear OS: this watch or its phone can't do it.</exception>
    /// <exception cref="ArgumentException">The watch can't come back from this address, or the page lacks what Wear OS wants.</exception>
    Task<WebAuthenticatorResult> AuthenticateAsync(WebAuthenticatorOptions options, CancellationToken cancellationToken = default);
}

/// <summary>What IWebAuthenticator shows.</summary>
public sealed class WebAuthenticatorOptions
{
    /// <summary>The sign-in page, with everything that the server wants to know.</summary>
    public required Uri Url { get; init; }

    /// <summary>Where the server sends the user back: what GetCallbackUrl returned, as in the page's redirect_uri.</summary>
    public required Uri CallbackUrl { get; init; }

    /// <summary>An Apple Watch: the page starts without the cookies of earlier sign-ins and leaves none. Else no effect.</summary>
    public bool PrefersEphemeralWebBrowserSession { get; init; }
}

/// <summary>What the server sent along with the user.</summary>
public sealed class WebAuthenticatorResult
{
    /// <summary>Reads the address that the server sent the user back to.</summary>
    /// <param name="callbackUri">The address, with the answer after its "?" or "#".</param>
    public WebAuthenticatorResult(Uri callbackUri)
    {
        CallbackUri = callbackUri;
        Properties = QueryText.Read(callbackUri);
    }

    /// <summary>The whole address.</summary>
    public Uri CallbackUri { get; }

    /// <summary>When the answer came.</summary>
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>The answer's values by their names, such as "code" and "state".</summary>
    public IReadOnlyDictionary<string, string> Properties { get; }

    /// <summary>The value "access_token".</summary>
    public string? AccessToken => Get("access_token");

    /// <summary>The value "refresh_token".</summary>
    public string? RefreshToken => Get("refresh_token");

    /// <summary>The value "id_token".</summary>
    public string? IdToken => Get("id_token");

    /// <summary>When the access token ends, from "expires_in".</summary>
    public DateTimeOffset? ExpiresIn => GetTime("expires_in");

    /// <summary>When the refresh token ends, from "refresh_token_expires_in".</summary>
    public DateTimeOffset? RefreshTokenExpiresIn => GetTime("refresh_token_expires_in");

    /// <summary>One of the answer's values.</summary>
    /// <param name="key">Its name.</param>
    /// <returns>The value, or null without one.</returns>
    public string? Get(string key)
    {
        return Properties.GetValueOrDefault(key);
    }

    /// <inheritdoc />
    // Codes and tokens don't belong into a log.
    public override string ToString()
    {
        return $"{nameof(WebAuthenticatorResult)} {{ {string.Join(", ", Properties.Keys)} }}";
    }

    private DateTimeOffset? GetTime(string key)
    {
        return int.TryParse(Get(key), out var seconds) ? Timestamp.AddSeconds(seconds) : null;
    }
}

/// <summary>MAUI's short form of IWebAuthenticator.AuthenticateAsync.</summary>
public static class WebAuthenticatorExtensions
{
    /// <summary>Shows the page and waits until the server sends the user back.</summary>
    /// <param name="webAuthenticator">The watch's authenticator.</param>
    /// <param name="url">The sign-in page, with everything that the server wants to know.</param>
    /// <param name="callbackUrl">Where the server sends the user back: what GetCallbackUrl returned.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>What the server sent along.</returns>
    public static Task<WebAuthenticatorResult> AuthenticateAsync(
        this IWebAuthenticator webAuthenticator, Uri url, Uri callbackUrl, CancellationToken cancellationToken = default)
    {
        return webAuthenticator.AuthenticateAsync(new WebAuthenticatorOptions { Url = url, CallbackUrl = callbackUrl }, cancellationToken);
    }
}
