using Watchious.Authentication;
using Xunit;

namespace Watchious.DeviceTests;

// Signing in needs a finger, an Apple account and the app's entitlement.
public sealed class AppleSignInTests
{
    private readonly AppleAccount _account = new();

    public AppleSignInTests()
    {
        _account.Start(() => { });
    }

    public async Task UnknownUserIsNotFound()
    {
        // Act
        var state = await _account.GetStateAsync("001234.nobody.5678").WaitAsync(TimeSpan.FromSeconds(30));

        // Assert
        Assert.Equal(AppleCredentialState.NotFound, state);
    }

    public async Task SignInWithoutTheEntitlementSaysWhatIsMissing()
    {
        // Act
        var exception = await Assert.ThrowsAnyAsync<Exception>(
            () => _account.SignInAsync(new AppleSignInOptions { IncludeFullNameScope = true, Nonce = "nonce" }).WaitAsync(TimeSpan.FromSeconds(60)));
        Watch.Write($"Sign in with Apple without the entitlement: {exception.GetType().Name} {exception.Message}");

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
        Assert.Contains("<WatchiousEntitlement Include=\"SignInWithApple\" />", exception.Message);
    }
}
