namespace Watchious.Essentials;

// Signs the user in without a password on the watch, and keeps the tokens in ISecureStorage:
//     builder.Services.AddOAuthSignIn(options => { options.ClientId = "..."; ... });
// Either with a code that the user confirms on another device (the OAuth 2.0 device authorization grant,
// https://www.rfc-editor.org/rfc/rfc8628), or with tokens that the phone app got for the watch.
public interface IOAuthSignIn
{
    // After SignInAsync, a WaitForUserAsync that ended with SignedIn, SignOutAsync, and when the server ended the sign-in.
    event EventHandler? SignedInChanged;

    // Show UserCode and Page, and call WaitForUserAsync at once.
    Task<SignInCode> RequestCodeAsync(CancellationToken cancellationToken = default);

    // Asks the server every few seconds, until the user has answered or the code has expired. It keeps trying while the watch
    // has no connection.
    Task<SignInResult> WaitForUserAsync(SignInCode code, CancellationToken cancellationToken = default);

    // With tokens that came from elsewhere, such as the phone app. ⚠️ They have to be the watch's own: servers that give a new
    // refresh token at each use sign both devices out when two share one.
    Task SignInAsync(OAuthTokens tokens);

    // Null: nobody is signed in. An expired access token is renewed first, which throws HttpRequestException without a
    // connection.
    Task<OAuthTokens?> GetTokensAsync(CancellationToken cancellationToken = default);

    // Forgets the tokens on the watch. They stay valid on the server.
    Task SignOutAsync();
}

public enum SignInResult
{
    SignedIn,

    // The user refused on the other device.
    Denied,

    // Nobody confirmed the code in time. Request a new one.
    Expired,
}

// The server refused for a reason that no user can change, such as an unknown client. Error is one of the codes of
// https://www.rfc-editor.org/rfc/rfc6749#section-5.2 or the server's own.
public sealed class OAuthException(string error, string? description)
    : InvalidOperationException(description is null ? $"The sign-in server answered '{error}'." : $"The sign-in server answered '{error}': {description}")
{
    public string Error { get; } = error;
}
