using Watchious.Authentication;
using Xunit;

namespace Watchious.DeviceTests;

// Signing in needs the app's entitlement, an Apple account, a passcode on the watch, and a finger also for its errors.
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
}
