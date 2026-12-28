using Watchious.Essentials;

namespace Watchious.Authentication;

// The Apple account of the preview, live mode and an app's tests: it asks in a dialog and tells the name only once, as Apple does.
internal sealed class SimulatedAppleAccount(ISimulatedWatch watch) : IAppleAccount
{
    private const string UserId = "made-up-apple-user";
    private bool _hasToldName;

    public void Start(Action onRevoked)
    {
    }

    public async Task<AppleSignInResult> SignInAsync(AppleSignInOptions options)
    {
        var isAllowed = await watch.ConfirmAsync("Sign in with Apple?", "With a made-up Apple account", "Continue", "Cancel");
        if (!isAllowed)
        {
            throw new TaskCanceledException("The user said no.");
        }

        var isFirst = !_hasToldName;
        _hasToldName = true;
        var hasName = isFirst && options.IncludeFullNameScope;
        return new AppleSignInResult
        {
            UserId = UserId,
            IdToken = "made-up-id-token",
            AuthorizationCode = "made-up-code",
            State = options.State,
            Email = isFirst && options.IncludeEmailScope ? "sam.apple@example.com" : null,
            Name = hasName ? "Sam Apple" : null,
            GivenName = hasName ? "Sam" : null,
            FamilyName = hasName ? "Apple" : null,
            RealUserStatus = isFirst ? AppleRealUserStatus.LikelyReal : AppleRealUserStatus.Unknown,
        };
    }

    // An app that kept the id starts signed in, also after the preview has started again.
    public Task<AppleCredentialState> GetStateAsync(string userId)
    {
        return Task.FromResult(userId == UserId ? AppleCredentialState.Authorized : AppleCredentialState.NotFound);
    }
}
