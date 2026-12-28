using Watchious.Essentials;

namespace Watchious.Authentication;

/// <summary>MAUI Essentials' IAppleSignInAuthenticator: Sign in with Apple, on an Apple Watch only.</summary>
/// <remarks>
/// <code>
/// var account = await AppleSignIn.AuthenticateAsync(new AppleSignInOptions { IncludeEmailScope = true, Nonce = nonce });
/// await Server.SignInAsync(account.IdToken, account.AuthorizationCode);
/// </code>
/// The app needs the entitlement SignInWithApple in its project.
/// </remarks>
public interface IAppleSignInAuthenticator
{
    /// <summary>Whether this watch has Sign in with Apple: true on an Apple Watch.</summary>
    bool IsSupported { get; }

    /// <summary>
    /// The user has ended the app's access to their Apple account in the settings, while the app was running. Sign them out. At the
    /// start of the app GetCredentialStateAsync tells it.
    /// </summary>
    event EventHandler? CredentialRevoked;

    /// <summary>Asks the user on the watch's own screen whether the app gets an account from their Apple account.</summary>
    /// <remarks>
    /// ⚠️ Apple tells the user's name only the first time that they sign in to the app on any of their devices, so keep it. Only a server
    /// can tell whether the token is real: https://developer.apple.com/documentation/signinwithapple/verifying-a-user.
    /// </remarks>
    /// <param name="options">What else the app wants to know. Null: only who the user is.</param>
    /// <param name="cancellationToken">Stops waiting. watchOS has no way to close its screen, so an answer after that is lost.</param>
    /// <returns>The user's account.</returns>
    /// <exception cref="TaskCanceledException">The user said no, or the app cancelled.</exception>
    /// <exception cref="FeatureNotSupportedException">It's no Apple Watch.</exception>
    /// <exception cref="InvalidOperationException">
    /// The watch can't do it, such as without an Apple account or a passcode, or because the app lacks the entitlement: the message has Apple's reason.
    /// Or Apple's screen is still open for a sign-in with other options.
    /// </exception>
    Task<AppleSignInResult> AuthenticateAsync(AppleSignInOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>Whether a user who signed in before still lets the app use their Apple account. Ask at each start of the app.</summary>
    /// <param name="userId">AppleSignInResult.UserId, which the app has kept.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>Whether the app still has access.</returns>
    /// <exception cref="FeatureNotSupportedException">It's no Apple Watch.</exception>
    /// <exception cref="InvalidOperationException">The watch can't tell. The message has Apple's reason.</exception>
    Task<AppleCredentialState> GetCredentialStateAsync(string userId, CancellationToken cancellationToken = default);
}

/// <summary>What the app wants to know beyond who the user is.</summary>
public sealed class AppleSignInOptions
{
    /// <summary>Asks for the user's name, which they can change before they agree.</summary>
    public bool IncludeFullNameScope { get; init; }

    /// <summary>Asks for the user's e-mail address, which they can hide behind one of Apple's.</summary>
    public bool IncludeEmailScope { get; init; }

    /// <summary>
    /// Comes back unchanged as "nonce" inside the IdToken, so that the server knows the token is for this sign-in. Servers often want the
    /// SHA-256 hash of a random text here, and that text along with the token.
    /// </summary>
    public string? Nonce { get; init; }

    /// <summary>Comes back unchanged as AppleSignInResult.State.</summary>
    public string? State { get; init; }

    internal bool IsSameAs(AppleSignInOptions other)
    {
        return IncludeFullNameScope == other.IncludeFullNameScope && IncludeEmailScope == other.IncludeEmailScope
            && Nonce == other.Nonce && State == other.State;
    }
}

/// <summary>A user who has signed in with Apple.</summary>
public sealed class AppleSignInResult
{
    /// <summary>Who the user is: the same text at each sign-in to the apps of one developer team, and no e-mail address.</summary>
    public required string UserId { get; init; }

    /// <summary>A JSON Web Token (JWT) that proves to a server who the user is.</summary>
    public string? IdToken { get; init; }

    /// <summary>What a server exchanges at Apple for tokens of its own: once, and soon, as it is short-lived.</summary>
    public string? AuthorizationCode { get; init; }

    /// <summary>AppleSignInOptions.State.</summary>
    public string? State { get; init; }

    /// <summary>⚠️ Only at the user's first sign-in, and only with IncludeEmailScope. After that it is in the IdToken.</summary>
    public string? Email { get; init; }

    /// <summary>The whole name as the watch's language writes it. ⚠️ Only at the user's first sign-in, and only with IncludeFullNameScope.</summary>
    public string? Name { get; init; }

    /// <summary>⚠️ Only at the user's first sign-in, and only with IncludeFullNameScope.</summary>
    public string? GivenName { get; init; }

    /// <summary>⚠️ Only at the user's first sign-in, and only with IncludeFullNameScope.</summary>
    public string? FamilyName { get; init; }

    /// <summary>
    /// Whether Apple takes the user for a real person, for an app that has to keep out bots. ⚠️ Only at the user's first sign-in.
    /// </summary>
    public AppleRealUserStatus RealUserStatus { get; init; }

    /// <inheritdoc />
    // Tokens and people's names don't belong into a log.
    public override string ToString()
    {
        return $"{nameof(AppleSignInResult)} {{ {nameof(RealUserStatus)} = {RealUserStatus} }}";
    }
}

/// <summary>Whether Apple takes a user for a real person.</summary>
public enum AppleRealUserStatus
{
    /// <summary>This watch can't tell.</summary>
    Unsupported,

    /// <summary>Apple doesn't know. Treat the user as any new one.</summary>
    Unknown,

    /// <summary>The user seems to be a real person.</summary>
    LikelyReal,
}

/// <summary>Whether an app may still use the Apple account of a user who signed in before.</summary>
public enum AppleCredentialState
{
    /// <summary>The user has ended the app's access. Sign them out.</summary>
    Revoked,

    /// <summary>The user is signed in.</summary>
    Authorized,

    /// <summary>This user never signed in to the app with the watch's Apple account. Show the sign-in.</summary>
    NotFound,

    /// <summary>
    /// The app belongs to another developer team now, so the user has another id:
    /// https://developer.apple.com/documentation/signinwithapple/transferring-your-apps-and-users-to-another-team
    /// </summary>
    Transferred,
}
