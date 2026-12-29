using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Authentication;
using Watchious.Essentials;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class AppleSignInTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);
    private readonly FakeAppleAccount _account = new();
    private readonly List<Exception> _failures = [];

    [Fact]
    public async Task SecondTap_WaitsForTheSameScreen()
    {
        // Arrange
        var authenticator = Create();

        // Act
        var first = authenticator.AuthenticateAsync(new AppleSignInOptions { IncludeEmailScope = true, Nonce = "n" }, TestContext.Current.CancellationToken);
        var second = authenticator.AuthenticateAsync(new AppleSignInOptions { IncludeEmailScope = true, Nonce = "n" }, TestContext.Current.CancellationToken);
        _account.Answers.Single().SetResult(new AppleSignInResult { UserId = "sam" });

        // Assert
        (await first.WaitAsync(Limit, TestContext.Current.CancellationToken)).UserId.ShouldBe("sam");
        (await second.WaitAsync(Limit, TestContext.Current.CancellationToken)).UserId.ShouldBe("sam");
    }

    public static TheoryData<AppleSignInOptions?> OtherOptions => new()
    {
        new AppleSignInOptions { Nonce = "another", State = "s" },
        new AppleSignInOptions { Nonce = "n", State = "another" },
        new AppleSignInOptions { Nonce = "n", State = "s", IncludeEmailScope = true },
        new AppleSignInOptions { Nonce = "n", State = "s", IncludeFullNameScope = true },
        (AppleSignInOptions?)null,
    };

    [Theory]
    [MemberData(nameof(OtherOptions), DisableDiscoveryEnumeration = true)]
    public void OtherSignIn_WhileTheScreenIsOpen_Throws(AppleSignInOptions? options)
    {
        // Arrange
        var authenticator = Create();
        _ = authenticator.AuthenticateAsync(new AppleSignInOptions { Nonce = "n", State = "s" }, TestContext.Current.CancellationToken);

        // Act
        Action act = () => _ = authenticator.AuthenticateAsync(options, TestContext.Current.CancellationToken);

        // Assert
        act.ShouldThrow<InvalidOperationException>().Message.ShouldContain("still open");
        _account.Answers.Count.ShouldBe(1);
    }

    [Fact]
    public async Task NextSignIn_AfterTheUsersNo_AsksAgain()
    {
        // Arrange
        var authenticator = Create();
        var first = authenticator.AuthenticateAsync(cancellationToken: TestContext.Current.CancellationToken);
        _account.Answers.Single().SetException(new TaskCanceledException());
        await Should.ThrowAsync<TaskCanceledException>(first.WaitAsync(Limit, TestContext.Current.CancellationToken));

        // Act
        _ = authenticator.AuthenticateAsync(new AppleSignInOptions { Nonce = "new" }, TestContext.Current.CancellationToken);

        // Assert
        _account.Answers.Count.ShouldBe(2);
        _account.Options!.Nonce.ShouldBe("new");
    }

    [Fact]
    public async Task CancelledToken_StopsWaiting_AndTheScreenStaysOpen()
    {
        // Arrange
        var authenticator = Create();
        using var stop = new CancellationTokenSource();
        var waiting = authenticator.AuthenticateAsync(cancellationToken: stop.Token);

        // Act
        await stop.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(waiting.WaitAsync(Limit, TestContext.Current.CancellationToken));
        using var stopAgain = new CancellationTokenSource();
        var stopped = authenticator.AuthenticateAsync(cancellationToken: stopAgain.Token);
        await stopAgain.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(stopped.WaitAsync(Limit, TestContext.Current.CancellationToken));
        var again = authenticator.AuthenticateAsync(cancellationToken: TestContext.Current.CancellationToken);
        _account.Answers.Single().SetResult(new AppleSignInResult { UserId = "sam" });

        // Assert
        (await again.WaitAsync(Limit, TestContext.Current.CancellationToken)).UserId.ShouldBe("sam");
    }

    [Fact]
    public void AlreadyCancelledToken_ShowsNothing()
    {
        // Arrange
        var authenticator = Create();

        // Act
        Action act = () => _ = authenticator.AuthenticateAsync(cancellationToken: new CancellationToken(canceled: true));

        // Assert
        act.ShouldThrow<OperationCanceledException>();
        _account.Answers.ShouldBeEmpty();
    }

    [Fact]
    public void EndedAccess_RaisesTheEvent_AndAFailingHandlerStopsNobody()
    {
        // Arrange
        var authenticator = Create();
        var count = 0;
        authenticator.CredentialRevoked += (_, _) => throw new InvalidOperationException("Mine");
        authenticator.CredentialRevoked += (sender, _) => count += ReferenceEquals(sender, authenticator) ? 1 : 100;

        // Act
        _account.OnRevoked!();

        // Assert
        count.ShouldBe(1);
        _failures.ShouldHaveSingleItem().Message.ShouldBe("Mine");
    }

    [Fact]
    public async Task State_IsAskedForTheUser()
    {
        // Arrange
        var authenticator = Create();

        // Act
        var state = await authenticator.GetCredentialStateAsync("sam", TestContext.Current.CancellationToken);

        // Assert
        state.ShouldBe(AppleCredentialState.Transferred);
        _account.UserId.ShouldBe("sam");
    }

    [Fact]
    public void State_OfNobody_Throws()
    {
        // Arrange
        var authenticator = Create();

        // Act
        Action act = () => _ = authenticator.GetCredentialStateAsync("", TestContext.Current.CancellationToken);

        // Assert
        act.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void WearOS_HasNoSignInWithApple()
    {
        // Arrange
        using var services = CreateServices(new FakeSimulatedWatch());
        var authenticator = services.GetRequiredService<IAppleSignInAuthenticator>();

        // Act
        Action signIn = () => _ = authenticator.AuthenticateAsync(cancellationToken: TestContext.Current.CancellationToken);
        Action state = () => _ = authenticator.GetCredentialStateAsync("sam", TestContext.Current.CancellationToken);

        // Assert
        authenticator.IsSupported.ShouldBeFalse();
        signIn.ShouldThrow<FeatureNotSupportedException>().Message.ShouldContain("SignInWithBrowserAsync");
        state.ShouldThrow<FeatureNotSupportedException>();
    }

    [Fact]
    public async Task MadeUpAccount_TellsTheNameOnlyOnce()
    {
        // Arrange
        using var services = CreateServices(new FakeSimulatedWatch { IsAppleWatch = true });
        var authenticator = services.GetRequiredService<IAppleSignInAuthenticator>();
        var options = new AppleSignInOptions { IncludeFullNameScope = true, IncludeEmailScope = true, State = "s" };

        // Act
        var first = await authenticator.AuthenticateAsync(options, TestContext.Current.CancellationToken);
        var second = await authenticator.AuthenticateAsync(options, TestContext.Current.CancellationToken);

        // Assert
        authenticator.IsSupported.ShouldBeTrue();
        (first.Name, first.GivenName, first.FamilyName, first.Email).ShouldBe(("Sam Apple", "Sam", "Apple", "sam.apple@example.com"));
        (second.Name, second.GivenName, second.FamilyName, second.Email).ShouldBe((null, null, null, null));
        (first.RealUserStatus, second.RealUserStatus).ShouldBe((AppleRealUserStatus.LikelyReal, AppleRealUserStatus.Unknown));
        (first.State, second.State).ShouldBe(("s", "s"));
        second.UserId.ShouldBe(first.UserId);
        (await authenticator.GetCredentialStateAsync(first.UserId, TestContext.Current.CancellationToken)).ShouldBe(AppleCredentialState.Authorized);
        (await authenticator.GetCredentialStateAsync("other", TestContext.Current.CancellationToken)).ShouldBe(AppleCredentialState.NotFound);
    }

    [Fact]
    public async Task MadeUpAccount_WithoutScopes_TellsNoName()
    {
        // Arrange
        using var services = CreateServices(new FakeSimulatedWatch { IsAppleWatch = true });

        // Act
        var account = await services.GetRequiredService<IAppleSignInAuthenticator>().AuthenticateAsync(cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        (account.Name, account.GivenName, account.FamilyName, account.Email).ShouldBe((null, null, null, null));
    }

    [Fact]
    public async Task MadeUpAccount_UsersNo_Cancels()
    {
        // Arrange
        using var services = CreateServices(new FakeSimulatedWatch { IsAppleWatch = true, Confirm = (_, _) => Task.FromResult(false) });
        var authenticator = services.GetRequiredService<IAppleSignInAuthenticator>();

        // Act
        Func<Task> act = () => authenticator.AuthenticateAsync(cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        await act.ShouldThrowAsync<TaskCanceledException>();
    }

    [Fact]
    public void Account_InALog_StaysSecret()
    {
        // Arrange
        var account = new AppleSignInResult
        {
            UserId = "secret-1", IdToken = "secret-2", AuthorizationCode = "secret-3", State = "secret-4", Email = "secret-5", Name = "secret-6",
            GivenName = "secret-7", FamilyName = "secret-8", RealUserStatus = AppleRealUserStatus.LikelyReal,
        };

        // Act
        var text = $"{account}";

        // Assert
        text.ShouldBe("AppleSignInResult { RealUserStatus = LikelyReal }");
    }

    private AppleSignInAuthenticator Create()
    {
        return new AppleSignInAuthenticator(_account, new WatchEvents((_, exception) => _failures.Add(exception)));
    }

    private static ServiceProvider CreateServices(ISimulatedWatch watch)
    {
        return new ServiceCollection()
            .AddSingleton(watch)
            .AddSingleton(new WatchEvents((_, _) => { }))
            .AddAppleSignIn()
            .BuildServiceProvider();
    }

    private sealed class FakeAppleAccount : IAppleAccount
    {
        public List<TaskCompletionSource<AppleSignInResult>> Answers { get; } = [];

        public AppleSignInOptions? Options { get; private set; }

        public string? UserId { get; private set; }

        public Action? OnRevoked { get; private set; }

        public void Start(Action onRevoked)
        {
            OnRevoked = onRevoked;
        }

        public Task<AppleSignInResult> SignInAsync(AppleSignInOptions options)
        {
            Options = options;
            Answers.Add(new TaskCompletionSource<AppleSignInResult>(TaskCreationOptions.RunContinuationsAsynchronously));
            return Answers[^1].Task;
        }

        public Task<AppleCredentialState> GetStateAsync(string userId)
        {
            UserId = userId;
            return Task.FromResult(AppleCredentialState.Transferred);
        }
    }
}
