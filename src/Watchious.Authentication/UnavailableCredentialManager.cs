using Watchious.Essentials;

namespace Watchious.Authentication;

// An Apple Watch.
internal sealed class UnavailableCredentialManager : ICredentialManager
{
    public bool IsSupported => false;

    public Task<CredentialAnswer> GetCredentialAsync(GetCredentialOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.ThrowIfEmpty();
        return Task.FromException<CredentialAnswer>(NotSupported());
    }

    public Task ClearCredentialStateAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromException(NotSupported());
    }

    private static FeatureNotSupportedException NotSupported()
    {
        return new FeatureNotSupportedException("Only Wear OS has the Credential Manager. On an Apple Watch a user signs in with IAppleSignInAuthenticator or IOAuthSignIn.");
    }
}
