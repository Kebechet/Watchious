using Watchious.Essentials;
using Xunit;

namespace Watchious.DeviceTests;

// The emulator has no phone that could show a page.
public sealed class WebAuthenticatorTests(IWebAuthenticator web, IAppInfo app)
{
    public void CallbackIsGooglesAddressOfThisApp()
    {
        // Act
        var callbackUrl = web.GetCallbackUrl(new Uri("com.example.app:/signed-in"));

        // Assert
        Assert.Equal($"https://wear.googleapis.com/3p_auth/{app.PackageName}", callbackUrl.OriginalString);
    }

    public async Task WithoutAPhoneItSaysSo()
    {
        // Arrange
        var page = CreatePage("response_type=code&client_id=watch&code_challenge=abc&code_challenge_method=S256");

        // Act
        var exception = await Assert.ThrowsAnyAsync<Exception>(() => web.AuthenticateAsync(page, web.GetCallbackUrl()));
        Watch.Write($"Sign-in without a phone: {exception.GetType().Name} {exception.Message}");

        // Assert
        Assert.IsType<PhoneUnavailableException>(exception);
    }

    public async Task WrongPageIsRefusedBeforeThePhoneIsAsked()
    {
        // Arrange
        var page = CreatePage("response_type=token&client_id=watch");

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => web.AuthenticateAsync(page, web.GetCallbackUrl()));
        await Assert.ThrowsAsync<ArgumentException>(() => web.AuthenticateAsync(page, new Uri("com.example.app:/signed-in")));
    }

    private Uri CreatePage(string query)
    {
        return new Uri($"https://login.example.com/authorize?{query}&redirect_uri={Uri.EscapeDataString(web.GetCallbackUrl().OriginalString)}");
    }
}
