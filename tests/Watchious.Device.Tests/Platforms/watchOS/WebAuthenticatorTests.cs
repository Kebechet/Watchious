using Watchious.Essentials;
using Xunit;

namespace Watchious.DeviceTests;

// The watch's own page needs a finger: the touch tests are for it.
public sealed class WebAuthenticatorTests(IWebAuthenticator web, IAppInfo app)
{
    public void CallbackIsThisAppsUnlessItHasItsOwn()
    {
        // Arrange
        var own = new Uri("com.example.app:/oauth");

        // Act & Assert
        Assert.Equal($"{app.PackageName.ToLowerInvariant()}:/signed-in", web.GetCallbackUrl().OriginalString);
        Assert.Equal(own, web.GetCallbackUrl(own));
    }

    public async Task CancellingClosesThePage()
    {
        // Arrange
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(3));

        // Act
        var signingIn = web.AuthenticateAsync(new Uri("https://example.com/authorize"), web.GetCallbackUrl(), cancellation.Token);

        // Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => signingIn);
        Assert.True(cancellation.IsCancellationRequested);
    }

    public async Task OnlyWebPagesAreShown()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => web.AuthenticateAsync(new Uri("tel:123"), web.GetCallbackUrl()));
    }
}
