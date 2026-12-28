using Watchious.Essentials;

namespace Watchious.Authentication;

// Without an account it's no Apple Watch.
internal sealed class AppleSignInAuthenticator : IAppleSignInAuthenticator
{
    private readonly IAppleAccount? _account;
    private readonly WatchEvents _events;
    private readonly Lock _lock = new();
    // What Apple's screen shows, also after the app has stopped waiting for it.
    private (AppleSignInOptions Options, Task<AppleSignInResult> Result)? _signIn;

    public AppleSignInAuthenticator(IAppleAccount? account, WatchEvents events)
    {
        _account = account;
        _events = events;
        account?.Start(OnRevoked);
    }

    public event EventHandler? CredentialRevoked;

    public bool IsSupported => _account is not null;

    public Task<AppleSignInResult> AuthenticateAsync(AppleSignInOptions? options = null, CancellationToken cancellationToken = default)
    {
        var account = GetAccount();
        cancellationToken.ThrowIfCancellationRequested();
        var wanted = options ?? new AppleSignInOptions();
        lock (_lock)
        {
            if (_signIn is not null && !_signIn.Value.Result.IsCompleted)
            {
                // A second tap on the same button. With another nonce the answer would be for the wrong sign-in.
                return _signIn.Value.Options.IsSameAs(wanted)
                    ? _signIn.Value.Result.WaitAsync(cancellationToken)
                    : throw new InvalidOperationException("Apple's screen for another sign-in is still open.");
            }

            var result = account.SignInAsync(wanted);
            _signIn = (wanted, result);
            return result.WaitAsync(cancellationToken);
        }
    }

    public Task<AppleCredentialState> GetCredentialStateAsync(string userId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(userId);
        return GetAccount().GetStateAsync(userId).WaitAsync(cancellationToken);
    }

    private IAppleAccount GetAccount()
    {
        return _account ?? throw new FeatureNotSupportedException(
            "Only an Apple Watch has Sign in with Apple. On Wear OS a user signs in with it on a web page: IOAuthSignIn.SignInWithBrowserAsync.");
    }

    private void OnRevoked()
    {
        _events.Raise(CredentialRevoked, this);
    }
}
