using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Essentials;
using Watchious.Messaging;
using Watchious.Samples.Counter;
using Xunit;

namespace Watchious.Core.Tests;

// The README's way for a phone app that signs the watch in.
public class SampleAccountTests
{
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
}
