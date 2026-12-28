namespace Watchious.Authentication;

/// <summary>What a user has saved to sign in with: a PasswordCredential, a PasskeyCredential or a GoogleCredential.</summary>
public abstract class SavedCredential
{
    private protected SavedCredential()
    {
    }

    // For the preview's question.
    internal abstract string Description { get; }

    internal abstract bool IsWantedBy(GetCredentialOptions options);

    /// <inheritdoc />
    // Passwords, tokens and people's names don't belong into a log.
    public sealed override string ToString()
    {
        return GetType().Name;
    }
}

/// <summary>A saved password.</summary>
/// <param name="userName">The user's name or e-mail address.</param>
/// <param name="password">The password.</param>
public sealed class PasswordCredential(string userName, string password) : SavedCredential
{
    /// <summary>The user's name or e-mail address.</summary>
    public string UserName { get; } = userName;

    /// <summary>The password.</summary>
    public string Password { get; } = password;

    internal override string Description => $"{UserName}, with the saved password";

    internal override bool IsWantedBy(GetCredentialOptions options)
    {
        return options.IncludePasswords;
    }
}

/// <summary>A passkey's answer to the server's question.</summary>
/// <param name="responseJson">The WebAuthn response, as JSON.</param>
public sealed class PasskeyCredential(string responseJson) : SavedCredential
{
    /// <summary>The WebAuthn response as JSON (AuthenticationResponseJSON), which the server checks with the user's public key.</summary>
    public string ResponseJson { get; } = responseJson;

    internal override string Description => "With the saved passkey";

    internal override bool IsWantedBy(GetCredentialOptions options)
    {
        return !string.IsNullOrEmpty(options.PasskeyRequestJson);
    }
}

/// <summary>A Google account.</summary>
/// <param name="idToken">What proves to a server who the user is.</param>
public sealed class GoogleCredential(string idToken) : SavedCredential
{
    /// <summary>
    /// A JSON Web Token (JWT) that proves to a server who the user is. Only the server can tell whether it is real:
    /// https://developers.google.com/identity/gsi/web/guides/verify-google-id-token.
    /// </summary>
    public string IdToken { get; } = idToken;

    /// <summary>The account's e-mail address. To tell users apart, the server takes "sub" of the IdToken, as an address can change.</summary>
    public string? Email { get; init; }

    /// <summary>The user's whole name.</summary>
    public string? Name { get; init; }

    /// <summary>The user's first name.</summary>
    public string? GivenName { get; init; }

    /// <summary>The user's last name.</summary>
    public string? FamilyName { get; init; }

    /// <summary>The address of the user's picture.</summary>
    public Uri? Picture { get; init; }

    internal override string Description => $"{Email ?? Name}, with the Google account";

    internal override bool IsWantedBy(GetCredentialOptions options)
    {
        return !string.IsNullOrEmpty(options.GoogleServerClientId);
    }
}
