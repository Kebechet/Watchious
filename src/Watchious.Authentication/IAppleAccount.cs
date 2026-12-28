namespace Watchious.Authentication;

// The Apple account behind IAppleSignInAuthenticator: AuthenticationServices, or the preview's made-up one.
internal interface IAppleAccount
{
    // onRevoked may come on any thread.
    void Start(Action onRevoked);

    Task<AppleSignInResult> SignInAsync(AppleSignInOptions options);

    Task<AppleCredentialState> GetStateAsync(string userId);
}
