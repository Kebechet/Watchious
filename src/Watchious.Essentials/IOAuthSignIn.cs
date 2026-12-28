namespace Watchious.Essentials;

/// <summary>Signs the user in without a password on the watch, and keeps the tokens in ISecureStorage.</summary>
/// <remarks>
/// <code>
/// builder.Services.AddOAuthSignIn(options =&gt;
/// {
///     options.ClientId = "...";
///     ...
/// });
/// </code>
/// On the server's own sign-in page (SignInWithBrowserAsync), with a code that the user confirms on another device (the OAuth 2.0
/// device authorization grant, <see href="https://www.rfc-editor.org/rfc/rfc8628" />), or with tokens that the phone app got for the
/// watch.
/// </remarks>
public interface IOAuthSignIn
{
    /// <summary>
    /// Somebody has signed in or out: after SignInAsync, a SignInWithBrowserAsync or WaitForUserAsync that ended with SignedIn,
    /// SignOutAsync, and when the server ended the sign-in.
    /// </summary>
    event EventHandler? SignedInChanged;

    /// <summary>Shows the server's sign-in page and gets the tokens.</summary>
    /// <remarks>
    /// OAuth's authorization code with PKCE (<see href="https://www.rfc-editor.org/rfc/rfc8252" />). An Apple Watch shows the page
    /// itself, Wear OS in the phone's browser. ⚠️ There nothing tells that the user has closed it, so show a button that cancels.
    /// The server must allow the address that IWebAuthenticator.GetCallbackUrl returns.
    /// </remarks>
    /// <param name="cancellationToken">Stops waiting for the user.</param>
    /// <returns>What the user did.</returns>
    /// <exception cref="PhoneUnavailableException">Wear OS: no phone is near.</exception>
    /// <exception cref="FeatureNotSupportedException">Wear OS: this watch or its phone can't do it.</exception>
    /// <exception cref="HttpRequestException">The user has signed in, but the watch has no connection to get the tokens.</exception>
    /// <exception cref="OAuthException">The server refused for a reason that no user can change.</exception>
    Task<SignInResult> SignInWithBrowserAsync(CancellationToken cancellationToken = default);

    /// <summary>Asks the server for a code that the user confirms on another device.</summary>
    /// <remarks>Show UserCode and Page, and call WaitForUserAsync at once.</remarks>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>The code, and where the user types it.</returns>
    Task<SignInCode> RequestCodeAsync(CancellationToken cancellationToken = default);

    /// <summary>Waits until the user has confirmed the code.</summary>
    /// <remarks>
    /// Asks the server every few seconds, until the user has answered or the code has expired. It keeps trying while the watch
    /// has no connection.
    /// </remarks>
    /// <param name="code">What RequestCodeAsync returned.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>What the user did.</returns>
    Task<SignInResult> WaitForUserAsync(SignInCode code, CancellationToken cancellationToken = default);

    /// <summary>Signs the user in with tokens that came from elsewhere, such as the phone app.</summary>
    /// <remarks>
    /// ⚠️ They have to be the watch's own: servers that give a new refresh token at each use sign both devices out when two
    /// share one.
    /// </remarks>
    /// <param name="tokens">The tokens.</param>
    /// <returns>A task that ends once they are stored.</returns>
    Task SignInAsync(OAuthTokens tokens);

    /// <summary>
    /// The tokens for the app's requests. An expired access token is renewed first, which throws HttpRequestException without a
    /// connection.
    /// </summary>
    /// <param name="cancellationToken">Stops the renewing.</param>
    /// <returns>The tokens, or null when nobody is signed in.</returns>
    Task<OAuthTokens?> GetTokensAsync(CancellationToken cancellationToken = default);

    /// <summary>Forgets the tokens on the watch. They stay valid on the server.</summary>
    /// <returns>A task that ends once they are gone.</returns>
    Task SignOutAsync();
}

/// <summary>How SignInWithBrowserAsync or WaitForUserAsync ended.</summary>
public enum SignInResult
{
    /// <summary>The user has signed in or confirmed the code, and the watch has the tokens.</summary>
    SignedIn,

    /// <summary>The user refused on the page or on the other device.</summary>
    Denied,

    /// <summary>Nobody confirmed the code in time. Request a new one.</summary>
    Expired,

    /// <summary>SignInWithBrowserAsync on an Apple Watch: the user closed the page.</summary>
    Cancelled,
}

/// <summary>The server refused for a reason that no user can change, such as an unknown client.</summary>
/// <param name="error">
/// One of the codes of <see href="https://www.rfc-editor.org/rfc/rfc6749#section-5.2" /> or the server's own.
/// </param>
/// <param name="description">What the server says about it.</param>
public sealed class OAuthException(string error, string? description)
    : InvalidOperationException(description is null ? $"The sign-in server answered '{error}'." : $"The sign-in server answered '{error}': {description}")
{
    /// <summary>
    /// One of the codes of <see href="https://www.rfc-editor.org/rfc/rfc6749#section-5.2" /> or the server's own.
    /// </summary>
    public string Error { get; } = error;
}
