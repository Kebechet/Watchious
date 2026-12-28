using Android.App;
using Android.Content;
using AndroidX.Credentials;
using AndroidX.Credentials.Exceptions;
using Google.Android.Libraries.Identity.GoogleId;
using Microsoft.Extensions.DependencyInjection;
using Watchious.Authentication;
using Watchious.Authentication.WearOS;
using Watchious.Essentials;
using Xunit;
using PasswordCredential = Watchious.Authentication.PasswordCredential;

namespace Watchious.DeviceTests;

// AndroidX's own library with a stand-in for what the watch shows (FakeCredentials.cs).
public sealed class CredentialManagerTests
{
    private readonly FakeCredentials _android = new();
    private readonly WearOSCredentialManager _credentials;
    private readonly WearOSCredentialManager _real;
    private readonly IAppLifecycle _lifecycle;
    private readonly IAppActivity _screen;

    public CredentialManagerTests(IServiceProvider services)
    {
        _screen = services.GetRequiredService<IAppActivity>();
        _credentials = new WearOSCredentialManager(_screen, () => _android);
        _real = new WearOSCredentialManager(_screen);
        _lifecycle = services.GetRequiredService<IAppLifecycle>();
    }

    public async Task PasswordComesBack()
    {
        // Arrange
        _android.Answer = new GetCredentialResponse(new AndroidX.Credentials.PasswordCredential("sam", "secret"));

        // Act
        var answer = await _credentials.GetCredentialAsync(new GetCredentialOptions { IncludePasswords = true, IsAutoSelectEnabled = true });

        // Assert
        var password = Assert.IsType<PasswordCredential>(answer.Credential);
        Assert.Equal(("sam", "secret", CredentialStatus.Chosen), (password.UserName, password.Password, answer.Status));
        var option = Assert.IsType<GetPasswordOption>(Assert.Single(_android.Request!.CredentialOptions.ToArray()));
        Assert.True(option.IsAutoSelectAllowed);
        Assert.IsAssignableFrom<Activity>(_android.Context);
    }

    public async Task PasskeyComesBack()
    {
        // Arrange
        const string Response = """{"id":"1","type":"public-key"}""";
        const string Request = """{"challenge":"AAAA","rpId":"example.com"}""";
        _android.Answer = new GetCredentialResponse(new PublicKeyCredential(Response));

        // Act
        var answer = await _credentials.GetCredentialAsync(new GetCredentialOptions { PasskeyRequestJson = Request });

        // Assert
        Assert.Equal(Response, Assert.IsType<PasskeyCredential>(answer.Credential).ResponseJson);
        Assert.Equal(Request, Assert.IsType<GetPublicKeyCredentialOption>(Assert.Single(_android.Request!.CredentialOptions.ToArray())).RequestJson);
    }

    // Google Play services send the account as a CustomCredential, which is only a name and a bundle.
    public async Task GoogleAccountComesBack()
    {
        // Arrange
        var picture = Android.Net.Uri.Parse("https://example.com/sam.png");
        var account = new GoogleIdTokenCredential("sam@example.com", "token", "Sam Example", "Example", "Sam", picture, null);
        _android.Answer = new GetCredentialResponse(new CustomCredential(account.Type, account.Data));

        // Act
        var answer = await _credentials.GetCredentialAsync(
            new GetCredentialOptions { GoogleServerClientId = "client", GoogleNonce = "nonce", OnlyAuthorizedGoogleAccounts = true });

        // Assert
        var google = Assert.IsType<GoogleCredential>(answer.Credential);
        Assert.Equal(
            ("token", "sam@example.com", "Sam Example", "Sam", "Example", "https://example.com/sam.png"),
            (google.IdToken, google.Email, google.Name, google.GivenName, google.FamilyName, google.Picture?.AbsoluteUri));
        var option = Assert.IsType<GetGoogleIdOption>(Assert.Single(_android.Request!.CredentialOptions.ToArray()));
        Assert.Equal(("client", "nonce", true, false), (option.ServerClientId, option.Nonce, option.FilterByAuthorizedAccounts, option.AutoSelectEnabled));
    }

    public async Task AllKindsAreAskedForAtOnce()
    {
        // Arrange
        _android.Answer = new NoCredentialException("Nothing.");

        // Act
        var answer = await _credentials.GetCredentialAsync(
            new GetCredentialOptions { IncludePasswords = true, PasskeyRequestJson = "{}", GoogleServerClientId = "client", IsAutoSelectEnabled = true });

        // Assert
        Assert.Equal((CredentialStatus.NothingSaved, null), (answer.Status, answer.Credential));
        Assert.Equal(3, _android.Request!.CredentialOptions.Count);
        Assert.True(_android.Request.CredentialOptions.OfType<GetGoogleIdOption>().Single().AutoSelectEnabled);
    }

    public async Task ClosedScreenIsNoError()
    {
        // Arrange
        _android.Answer = new GetCredentialCancellationException("The user closed it.");

        // Act
        var answer = await _credentials.GetCredentialAsync(new GetCredentialOptions { IncludePasswords = true });

        // Assert
        Assert.Equal((CredentialStatus.Cancelled, null), (answer.Status, answer.Credential));
    }

    public async Task FailuresSayWhy()
    {
        // Arrange
        var options = new GetCredentialOptions { IncludePasswords = true };

        // Act
        _android.Answer = new GetCredentialProviderConfigurationException("None is there.");
        var missing = await Assert.ThrowsAsync<FeatureNotSupportedException>(() => _credentials.GetCredentialAsync(options));
        _android.Answer = new GetCredentialUnknownException("It broke.");
        var failed = await Assert.ThrowsAsync<InvalidOperationException>(() => _credentials.GetCredentialAsync(options));
        _android.Answer = new ClearCredentialUnknownException("It broke too.");
        var notCleared = await Assert.ThrowsAsync<InvalidOperationException>(() => _credentials.ClearCredentialStateAsync());

        // Assert
        Assert.Contains("None is there.", missing.Message);
        Assert.Contains("GetCredentialUnknownException): It broke.", failed.Message);
        Assert.Contains("ClearCredentialUnknownException): It broke too.", notCleared.Message);
    }

    public async Task CancellingClosesTheWatchsScreen()
    {
        // Arrange
        using var cancellation = new CancellationTokenSource();

        // Act
        var asking = _credentials.GetCredentialAsync(new GetCredentialOptions { IncludePasswords = true }, cancellation.Token);
        var wasOpen = !asking.IsCompleted;
        await cancellation.CancelAsync();

        // Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => asking);
        Assert.True(wasOpen);
        Assert.True(_android.Signal!.IsCanceled);
    }

    public async Task SigningOutTellsTheProviders()
    {
        // Act
        await _credentials.ClearCredentialStateAsync();

        // Assert
        Assert.NotNull(_android.ClearRequest);
    }

    public async Task RealManagerAnswersASignOut()
    {
        // Act
        var clearing = _real.ClearCredentialStateAsync().WaitAsync(TimeSpan.FromSeconds(60));
        await Task.WhenAny(clearing);
        var failure = clearing.Exception?.InnerException;
        Watch.Write($"Credential Manager after a sign-out: {(failure is null ? "cleared" : $"{failure.GetType().Name} {failure.Message}")}");

        // Assert
        // What a watch without a Google account may answer, and what the package says that it throws.
        Assert.True(failure is null or InvalidOperationException or FeatureNotSupportedException, failure?.ToString());
    }

    // Without a saved account a watch shows an empty choice (Wear OS 5 and 6), or says so at once (Wear OS 7).
    public async Task RealManagerAnswersWithoutAnAccount()
    {
        // Arrange
        using var cancellation = new CancellationTokenSource();

        // Act
        var asking = _real.GetCredentialAsync(new GetCredentialOptions { IncludePasswords = true }, cancellation.Token);
        await Eventually.IsTrueAsync(() => _lifecycle.State != AppState.Active || asking.IsCompleted, TimeSpan.FromSeconds(60));
        await Task.WhenAny(asking, Task.Delay(TimeSpan.FromSeconds(3)));

        // Assert
        if (asking.IsCompleted)
        {
            var answer = await asking;
            Watch.Write($"Credential Manager without an account: {answer.Status}");
            Assert.Equal(CredentialStatus.NothingSaved, answer.Status);
            return;
        }

        Watch.Write("Credential Manager without an account: a screen");
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => asking);

        // Not every watch closes its screen then.
        var activity = (Activity)_screen.Activity!;
        activity.StartActivity(new Intent(activity, activity.Class).AddFlags(ActivityFlags.ClearTop | ActivityFlags.SingleTop));
        await Eventually.IsTrueAsync(() => _lifecycle.State == AppState.Active);
    }
}
