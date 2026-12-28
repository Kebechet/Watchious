using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Authentication;
using Watchious.Essentials;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class CredentialManagerTests
{
    private static readonly PasswordCredential Password = new("sam@example.com", "secret-1");
    private static readonly PasskeyCredential Passkey = new("""{"id":"secret-2"}""");
    private static readonly GoogleCredential Google = new("secret-3") { Email = "sam@gmail.example", Name = "Sam" };
    private readonly List<string> _questions = [];

    [Fact]
    public async Task EachKind_IsFoundOnlyWhenTheAppAsksForIt()
    {
        // Arrange
        using var services = CreateServices(Password, Passkey, Google);
        var credentials = services.GetRequiredService<ICredentialManager>();

        // Act
        var password = await credentials.GetCredentialAsync(new GetCredentialOptions { IncludePasswords = true }, TestContext.Current.CancellationToken);
        var passkey = await credentials.GetCredentialAsync(new GetCredentialOptions { PasskeyRequestJson = "{}" }, TestContext.Current.CancellationToken);
        var google = await credentials.GetCredentialAsync(new GetCredentialOptions { GoogleServerClientId = "id" }, TestContext.Current.CancellationToken);

        // Assert
        credentials.IsSupported.ShouldBeTrue();
        password.Status.ShouldBe(CredentialStatus.Chosen);
        password.Credential.ShouldBeSameAs(Password);
        passkey.Credential.ShouldBeSameAs(Passkey);
        google.Credential.ShouldBeSameAs(Google);
        _questions.ShouldBe(
        [
            "Sign in? sam@example.com, with the saved password",
            "Sign in? With the saved passkey",
            "Sign in? sam@gmail.example, with the Google account",
        ]);
    }

    [Fact]
    public async Task NothingThatFits_AsksNobody()
    {
        // Arrange
        using var services = CreateServices(Google);

        // Act
        var answer = await services.GetRequiredService<ICredentialManager>()
            .GetCredentialAsync(new GetCredentialOptions { IncludePasswords = true, PasskeyRequestJson = "{}" }, TestContext.Current.CancellationToken);

        // Assert
        answer.Status.ShouldBe(CredentialStatus.NothingSaved);
        answer.Credential.ShouldBeNull();
        _questions.ShouldBeEmpty();
    }

    [Fact]
    public async Task UsersNo_IsAnAnswer()
    {
        // Arrange
        using var services = CreateServices(new FakeSimulatedWatch { Confirm = (_, _) => Task.FromResult(false) }, Password);

        // Act
        var answer = await services.GetRequiredService<ICredentialManager>()
            .GetCredentialAsync(new GetCredentialOptions { IncludePasswords = true }, TestContext.Current.CancellationToken);

        // Assert
        answer.Status.ShouldBe(CredentialStatus.Cancelled);
        answer.Credential.ShouldBeNull();
    }

    [Fact]
    public async Task CancelledToken_StopsWaiting()
    {
        // Arrange
        using var services = CreateServices(new FakeSimulatedWatch { Confirm = (_, _) => new TaskCompletionSource<bool>().Task }, Password);
        using var stop = new CancellationTokenSource();
        var waiting = services.GetRequiredService<ICredentialManager>().GetCredentialAsync(new GetCredentialOptions { IncludePasswords = true }, stop.Token);

        // Act
        await stop.CancelAsync();

        // Assert
        await Should.ThrowAsync<OperationCanceledException>(waiting.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OptionsWithoutAnyKind_Throw(bool isAppleWatch)
    {
        // Arrange
        using var services = CreateServices(new FakeSimulatedWatch { IsAppleWatch = isAppleWatch }, Password);
        var credentials = services.GetRequiredService<ICredentialManager>();

        // Act
        Func<Task> act = () => credentials.GetCredentialAsync(new GetCredentialOptions { IsAutoSelectEnabled = true }, TestContext.Current.CancellationToken);

        // Assert
        (await act.ShouldThrowAsync<ArgumentException>()).Message.ShouldContain("IncludePasswords");
    }

    [Fact]
    public async Task AppleWatch_HasNoCredentialManager()
    {
        // Arrange
        using var services = CreateServices(new FakeSimulatedWatch { IsAppleWatch = true }, Password);
        var credentials = services.GetRequiredService<ICredentialManager>();

        // Act
        Func<Task> get = () => credentials.GetCredentialAsync(new GetCredentialOptions { IncludePasswords = true }, TestContext.Current.CancellationToken);
        Func<Task> clear = () => credentials.ClearCredentialStateAsync(TestContext.Current.CancellationToken);

        // Assert
        credentials.IsSupported.ShouldBeFalse();
        await get.ShouldThrowAsync<FeatureNotSupportedException>();
        await clear.ShouldThrowAsync<FeatureNotSupportedException>();
    }

    [Fact]
    public void Credentials_InALog_StaySecret()
    {
        // Act
        var texts = new SavedCredential[] { Password, Passkey, Google }.Select(credential => $"{credential}");

        // Assert
        texts.ShouldBe(["PasswordCredential", "PasskeyCredential", "GoogleCredential"]);
    }

    private ServiceProvider CreateServices(params SavedCredential[] saved)
    {
        var watch = new FakeSimulatedWatch
        {
            Confirm = (title, message) =>
            {
                _questions.Add($"{title} {message}");
                return Task.FromResult(true);
            },
        };
        return CreateServices(watch, saved);
    }

    private static ServiceProvider CreateServices(ISimulatedWatch watch, params SavedCredential[] saved)
    {
        return new ServiceCollection().AddSingleton(watch).AddCredentialManager(saved).BuildServiceProvider();
    }
}
