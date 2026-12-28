using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Authentication;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

// The Counter sample's page for the accounts that a watch has already.
public sealed class SampleSavedAccountsTests
{
    [Fact]
    public async Task AppleAccount_StaysSignedIn_UntilTheUserSignsOut()
    {
        // Arrange
        await using var watch = await StartAsync(WatchPlatform.watchOS);

        // Act
        var description = watch.Find<Button>("Sign in with Apple").GetAttribute("Description");
        await watch.Find<Button>("Sign in with Apple").TapAsync();
        await watch.WaitForAsync("With a made-up Apple account", cancellationToken: TestContext.Current.CancellationToken);
        await watch.Find<Button>("Continue").TapAsync();
        await watch.WaitForAsync("Signed in", cancellationToken: TestContext.Current.CancellationToken);
        await watch.GoBackAsync();
        await watch.OpenRouteAsync(Route);
        await watch.WaitForAsync("Signed in", cancellationToken: TestContext.Current.CancellationToken);
        var name = watch.Find("Signed in").GetAttribute("Value");
        await watch.Find<Button>("Sign out").TapAsync();
        await watch.WaitForAsync<Button>("Sign in with Apple", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        description.ShouldBe("Sign in with Apple");
        name.ShouldBe("Sam Apple");
        watch.FindAll<Button>().Count.ShouldBe(1);
    }

    [Fact]
    public async Task EndedAccess_SignsTheUserOut()
    {
        // Arrange
        await using var watch = await StartAsync(WatchPlatform.watchOS);
        var storage = watch.Services.GetRequiredService<ISecureStorage>();
        await storage.SetAsync("saved_accounts_apple_user", "somebody else");
        await storage.SetAsync("saved_accounts_name", "Somebody");

        // Act
        await watch.GoBackAsync();
        await watch.OpenRouteAsync(Route);

        // Assert
        await watch.WaitForAsync("You ended the app's access to your Apple account.", cancellationToken: TestContext.Current.CancellationToken);
        watch.Find<Button>("Sign in with Apple").ShouldNotBeNull();
    }

    [Fact]
    public async Task AccessEndedOnTheOpenPage_SignsTheUserOut_AndAClosedPageHearsNothing()
    {
        // Arrange
        var apple = new FakeAppleSignIn();
        await using var watch = await StartAsync(WatchPlatform.watchOS, services => services.AddSingleton<IAppleSignInAuthenticator>(apple));
        var storage = watch.Services.GetRequiredService<ISecureStorage>();

        // Act
        await SignInAsync();
        apple.EndAccess();
        await watch.WaitForAsync<Button>("Sign in with Apple", cancellationToken: TestContext.Current.CancellationToken);
        var afterTheEnd = await storage.GetAsync("saved_accounts_apple_user");
        await SignInAsync();
        await watch.GoBackAsync();
        apple.EndAccess();

        // Assert
        afterTheEnd.ShouldBeNull();
        (await storage.GetAsync("saved_accounts_apple_user")).ShouldBe("apple-user");
        apple.HasListener.ShouldBeFalse();

        async Task SignInAsync()
        {
            await watch.Find<Button>("Sign in with Apple").TapAsync();
            await watch.WaitForAsync("Signed in", cancellationToken: TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task SignOut_TellsTheCredentialManager()
    {
        // Arrange
        var credentials = new FakeCredentialManager();
        await using var watch = await StartAsync(WatchPlatform.WearOS, services => services.AddSingleton<ICredentialManager>(credentials));

        // Act
        await watch.Find<Button>("Use a saved account").TapAsync();
        await watch.WaitForAsync<Button>("Sign out", cancellationToken: TestContext.Current.CancellationToken);
        await watch.Find<Button>("Sign out").TapAsync();
        await watch.WaitForAsync<Button>("Use a saved account", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        credentials.Clears.ShouldBe(1);
    }

    [Fact]
    public async Task SavedPassword_SignsInOnWearOS()
    {
        // Arrange
        await using var watch = await StartAsync(WatchPlatform.WearOS);

        // Act
        var buttons = watch.FindAll<Button>().Count;
        await watch.Find<Button>("Use a saved account").TapAsync();
        await watch.WaitForAsync("sam@example.com, with the saved password", cancellationToken: TestContext.Current.CancellationToken);
        await watch.Find<Button>("Sign in").TapAsync();

        // Assert
        await watch.WaitForAsync<Button>("Sign out", cancellationToken: TestContext.Current.CancellationToken);
        watch.Find("Signed in").GetAttribute("Value").ShouldBe("sam@example.com");
        buttons.ShouldBe(1);
    }

    [Fact]
    public async Task WatchWithoutSavedAccounts_SaysSo()
    {
        // Arrange
        await using var watch = await StartAsync(WatchPlatform.WearOS, services => services.AddCredentialManager());

        // Act
        await watch.Find<Button>("Use a saved account").TapAsync();

        // Assert
        await watch.WaitForAsync("Nothing is saved for this app.", cancellationToken: TestContext.Current.CancellationToken);
    }

    private const string Route = "/saved-accounts";

    private static Task<TestWatch> StartAsync(WatchPlatform platform, Action<IServiceCollection>? configure = null)
    {
        return TestWatch.StartAsync(
            CounterApp.CreateWatchiousApp, new TestWatchOptions { Platform = platform, Route = Route, ConfigureServices = configure });
    }

    private sealed class FakeAppleSignIn : IAppleSignInAuthenticator
    {
        public event EventHandler? CredentialRevoked;

        public bool IsSupported => true;

        public bool HasListener => CredentialRevoked is not null;

        public void EndAccess()
        {
            CredentialRevoked?.Invoke(this, EventArgs.Empty);
        }

        public Task<AppleSignInResult> AuthenticateAsync(AppleSignInOptions? options = null, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new AppleSignInResult { UserId = "apple-user" });
        }

        public Task<AppleCredentialState> GetCredentialStateAsync(string userId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(AppleCredentialState.Authorized);
        }
    }

    private sealed class FakeCredentialManager : ICredentialManager
    {
        public bool IsSupported => true;

        public int Clears { get; private set; }

        public Task<CredentialAnswer> GetCredentialAsync(GetCredentialOptions options, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new CredentialAnswer(CredentialStatus.Chosen, new PasswordCredential("sam", "secret")));
        }

        public Task ClearCredentialStateAsync(CancellationToken cancellationToken = default)
        {
            Clears++;
            return Task.CompletedTask;
        }
    }
}
