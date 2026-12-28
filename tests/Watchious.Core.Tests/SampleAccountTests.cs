using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Messaging;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

// The README's way for a phone app that signs the watch in.
public class SampleAccountTests
{
    [Fact]
    public async Task ClosedBrowser_LeavesThePageAsItWas()
    {
        // Arrange
        await using var watch = await StartAsync(new TestWatchOptions());

        // Act
        await watch.Find<Button>("Sign in").TapAsync();
        await watch.WaitForAsync("demo.duendesoftware.com", cancellationToken: TestContext.Current.CancellationToken);
        await watch.Find<Button>("Cancel").TapAsync();
        await watch.WaitForAsync<Button>("Use a code", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        watch.FindAll<Label>().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(WatchPlatform.WearOS, "Go on in the browser of your phone")]
    [InlineData(WatchPlatform.watchOS, "Go on in the browser")]
    public async Task Cancel_WhileTheBrowserIsOpen_StopsWaiting(WatchPlatform platform, string expected)
    {
        // Arrange
        var web = new OpenBrowser();
        await using var watch = await StartAsync(
            new TestWatchOptions { Platform = platform, ConfigureServices = services => services.AddSingleton<IWebAuthenticator>(web) });

        // Act
        await watch.Find<Button>("Sign in").TapAsync();
        var texts = watch.FindAll<Label>();
        await watch.Find<Button>("Cancel").TapAsync();
        await watch.WaitForAsync<Button>("Sign in", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        texts.ShouldHaveSingleItem().Text.ShouldBe(expected);
        web.Cancellation.IsCancellationRequested.ShouldBeTrue();
        QueryText.Read(web.Page!)["client_id"].ShouldBe("interactive.public");
        web.Page!.AbsoluteUri.ShouldStartWith("https://demo.duendesoftware.com/connect/authorize?");
    }

    [Fact]
    public async Task WithoutAPhone_ThePageSaysSo()
    {
        // Arrange
        var web = new OpenBrowser(new PhoneUnavailableException("None is near."));
        await using var watch = await StartAsync(new TestWatchOptions { ConfigureServices = services => services.AddSingleton<IWebAuthenticator>(web) });

        // Act
        await watch.Find<Button>("Sign in").TapAsync();

        // Assert
        await watch.WaitForAsync("Your phone isn't near", cancellationToken: TestContext.Current.CancellationToken);
        watch.Find<Button>("Use a code").ShouldNotBeNull();
    }

    [Fact]
    public async Task TokensFromThePhone_SignTheWatchIn_AndStayOutOfTheLog()
    {
        // Arrange
        await using var app = SampleApp.Create();
        var signIn = app.Services.GetRequiredService<IOAuthSignIn>();
        var preferences = app.Services.GetRequiredService<IPreferences>();
        var handlers = app.Services.GetServices<IPhoneMessageHandler>().ToList();
        var plan = new Dictionary<string, string> { ["plan"] = "Plan 1" };
        var tokens = new Dictionary<string, string> { [PhonePayloadExtensions.PayloadKey] = """{"AccessToken":"access-1","RefreshToken":"refresh-1"}""" };

        // Act
        await SendAsync(plan);
        var tokensAfterPlan = await signIn.GetTokensAsync(TestContext.Current.CancellationToken);
        await SendAsync(tokens);
        var tokensAfterTokens = await signIn.GetTokensAsync(TestContext.Current.CancellationToken);
        await signIn.SignOutAsync();

        // Assert
        tokensAfterPlan.ShouldBeNull();
        tokensAfterTokens.ShouldBe(new OAuthTokens("access-1", "refresh-1"));
        var log = string.Join('\n', PhoneLog.GetLines(preferences));
        log.ShouldContain("Plan 1");
        log.ShouldNotContain("access-1");

        async Task SendAsync(Dictionary<string, string> userInfo)
        {
            foreach (var handler in handlers)
            {
                await handler.OnUserInfoReceivedAsync(userInfo, TestContext.Current.CancellationToken);
            }
        }
    }

    private static Task<TestWatch> StartAsync(TestWatchOptions options)
    {
        options.Route = "/account";
        return TestWatch.StartAsync(CounterApp.CreateWatchiousApp, options);
    }

    // The user doesn't come back, unless something is wrong.
    private sealed class OpenBrowser(Exception? failure = null) : IWebAuthenticator
    {
        public Uri? Page { get; private set; }

        public CancellationToken Cancellation { get; private set; }

        public Uri GetCallbackUrl(Uri? appleUrl = null) => new("com.example.app:/signed-in");

        public async Task<WebAuthenticatorResult> AuthenticateAsync(WebAuthenticatorOptions options, CancellationToken cancellationToken = default)
        {
            Page = options.Url;
            Cancellation = cancellationToken;
            if (failure is not null)
            {
                throw failure;
            }

            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("The user never comes back.");
        }
    }
}
