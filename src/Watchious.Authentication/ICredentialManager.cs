using Watchious.Essentials;

namespace Watchious.Authentication;

/// <summary>
/// Android's Credential Manager, on Wear OS only: signs the user in with a password, a passkey or a Google account that they have saved,
/// without typing.
/// </summary>
/// <remarks>
/// <code>
/// var answer = await Credentials.GetCredentialAsync(new GetCredentialOptions { IncludePasswords = true });
/// if (answer.Credential is null)
/// {
///     // Nothing is saved, or the user wants something else: go on with IOAuthSignIn, for example.
/// }
/// </code>
/// A watch can't save a new password or passkey. The user does that on the phone or in a browser.
/// </remarks>
public interface ICredentialManager
{
    /// <summary>Whether this watch has the Credential Manager: true on Wear OS.</summary>
    bool IsSupported { get; }

    /// <summary>Shows what the user has saved for this app on the watch's own screen, and gives the app the one they choose.</summary>
    /// <remarks>
    /// ⚠️ A watch may show its screen also when nothing is saved. The user closes it then, which is Cancelled and not NothingSaved.
    /// </remarks>
    /// <param name="options">What the app can sign in with. At least one kind.</param>
    /// <param name="cancellationToken">
    /// Stops waiting. The watch's screen closes too when it is Android's own (seen on Wear OS 6). The one of Google Play services stays open until
    /// the user closes it (seen on Wear OS 5).
    /// </param>
    /// <returns>The credential, or why there is none.</returns>
    /// <exception cref="ArgumentException">The options have no kind of credential.</exception>
    /// <exception cref="TaskCanceledException">The app cancelled.</exception>
    /// <exception cref="FeatureNotSupportedException">It's an Apple Watch, or this Wear OS watch has no provider of credentials.</exception>
    /// <exception cref="InvalidOperationException">The app isn't on the screen, or it failed. The message has Android's reason.</exception>
    Task<CredentialAnswer> GetCredentialAsync(GetCredentialOptions options, CancellationToken cancellationToken = default);

    /// <summary>Call it when the user signs out, so that the next sign-in asks them again instead of taking the same account.</summary>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>A task that completes once the providers know.</returns>
    /// <exception cref="FeatureNotSupportedException">It's an Apple Watch, or this Wear OS watch has no provider of credentials.</exception>
    /// <exception cref="InvalidOperationException">It failed. The message has Android's reason.</exception>
    Task ClearCredentialStateAsync(CancellationToken cancellationToken = default);
}

/// <summary>What an app can sign in with.</summary>
public sealed class GetCredentialOptions
{
    /// <summary>Saved passwords.</summary>
    /// <remarks>
    /// ⚠️ The app's website and the app have to name each other:
    /// https://developer.android.com/identity/credential-manager/prerequisites#configure-digital-asset-links.
    /// </remarks>
    public bool IncludePasswords { get; init; }

    /// <summary>
    /// Passkeys: the server's WebAuthn request as JSON (PublicKeyCredentialRequestOptions), with a challenge that is new each time. The
    /// app's website has to name the app, as for passwords.
    /// </summary>
    public string? PasskeyRequestJson { get; init; }

    /// <summary>
    /// Google accounts: the client id of the app's server in the Google Cloud console, one of the type "Web application". The project
    /// there also needs an Android client with the app's id and signature.
    /// </summary>
    public string? GoogleServerClientId { get; init; }

    /// <summary>Comes back unchanged as "nonce" inside the Google account's IdToken, so that the server knows the token is for this sign-in.</summary>
    public string? GoogleNonce { get; init; }

    /// <summary>
    /// Only Google accounts that have signed in to the app before, on any device. Google recommends to ask with it first, and without it
    /// when there is none.
    /// </summary>
    public bool OnlyAuthorizedGoogleAccounts { get; init; }

    /// <summary>Signs in without a question when there is only one that fits and the user allows that.</summary>
    public bool IsAutoSelectEnabled { get; init; }

    internal void ThrowIfEmpty()
    {
        if (!IncludePasswords && string.IsNullOrEmpty(PasskeyRequestJson) && string.IsNullOrEmpty(GoogleServerClientId))
        {
            throw new ArgumentException(
                $"Say what the app can sign in with: {nameof(IncludePasswords)}, {nameof(PasskeyRequestJson)} or {nameof(GoogleServerClientId)}.");
        }
    }
}

/// <summary>What ICredentialManager.GetCredentialAsync has to say.</summary>
/// <param name="status">Whether there is a credential, or why not.</param>
/// <param name="credential">What the user has chosen.</param>
public sealed class CredentialAnswer(CredentialStatus status, SavedCredential? credential = null)
{
    /// <summary>Whether there is a credential, or why not.</summary>
    public CredentialStatus Status { get; } = status;

    /// <summary>A PasswordCredential, a PasskeyCredential or a GoogleCredential. Null without one: go on with the app's other way to sign in.</summary>
    public SavedCredential? Credential { get; } = credential;
}

/// <summary>Whether the user has signed in with a saved credential.</summary>
public enum CredentialStatus
{
    /// <summary>The user has chosen one.</summary>
    Chosen,

    /// <summary>The user has closed the watch's screen without one.</summary>
    Cancelled,

    /// <summary>The user has nothing saved that fits.</summary>
    NothingSaved,
}
