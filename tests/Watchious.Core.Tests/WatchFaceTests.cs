using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Essentials;
using Watchious.Glance;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

// IWatchFace, the app's own face on Wear OS 6 and later.
public sealed class WatchFaceTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);

    private readonly FakePermissions _permissions = new();
    private readonly FakeWatch _watch = new();

    private WatchFace Face => new(_permissions, _watch);

    [Fact]
    public async Task InstalledFace_BecomesTheActiveOne_AfterTheUsersYes()
    {
        // Arrange
        _watch.State = WatchFaceState.Installed;

        // Act
        var isActive = await Face.ActivateAsync(TestContext.Current.CancellationToken);

        // Assert
        isActive.ShouldBeTrue();
        _watch.Calls.ShouldBe(["state", "activate"]);
        var permission = Activator.CreateInstance(_permissions.Asked.ShouldHaveSingleItem()).ShouldBeAssignableTo<Permissions.AndroidPermission>()!;
        permission.RequiredPermissions.ShouldBe(["com.google.wear.permission.SET_PUSHED_WATCH_FACE_AS_ACTIVE"]);
    }

    [Fact]
    public async Task RemovedFace_IsInstalledAgain_BeforeTheQuestion()
    {
        // Arrange
        _watch.State = WatchFaceState.NotInstalled;
        _permissions.Question = new TaskCompletionSource<PermissionStatus>();

        // Act
        var activation = Face.ActivateAsync(TestContext.Current.CancellationToken);
        var beforeTheAnswer = _watch.Calls.ToList();
        _permissions.Question.SetResult(PermissionStatus.Denied);
        var isActive = await activation;

        // Assert
        beforeTheAnswer.ShouldBe(["state", "install"]);
        isActive.ShouldBeFalse();
        _watch.Calls.ShouldBe(["state", "install"]);
        _watch.State.ShouldBe(WatchFaceState.Installed);
    }

    [Fact]
    public async Task WatchThatRefuses_IsNoError()
    {
        // Arrange
        _watch.State = WatchFaceState.Installed;
        _watch.Activated = WatchFaceState.Installed;

        // Act
        var isActive = await Face.ActivateAsync(TestContext.Current.CancellationToken);

        // Assert
        isActive.ShouldBeFalse();
        _watch.Calls.ShouldBe(["state", "activate"]);
    }

    [Fact]
    public async Task ActiveFace_NeedsNoQuestion()
    {
        // Arrange
        _watch.State = WatchFaceState.Active;

        // Act
        var isActive = await Face.ActivateAsync(TestContext.Current.CancellationToken);

        // Assert
        isActive.ShouldBeTrue();
        _permissions.Asked.ShouldBeEmpty();
        _watch.Calls.ShouldBe(["state"]);
    }

    [Fact]
    public async Task WatchWithoutFacesOfApps_IsNotAsked()
    {
        // Arrange
        _watch.IsSupported = false;

        // Act
        var state = await Face.GetStateAsync(TestContext.Current.CancellationToken);
        var activation = () => Face.ActivateAsync(TestContext.Current.CancellationToken);

        // Assert
        state.ShouldBe(WatchFaceState.NotSupported);
        await activation.ShouldThrowAsync<FeatureNotSupportedException>();
        _watch.Calls.ShouldBeEmpty();
        _permissions.Asked.ShouldBeEmpty();
    }

    [Fact]
    public async Task CancelledWait_Ends_ThoughTheWatchDoesNotAnswer()
    {
        // Arrange
        _watch.Answer = new TaskCompletionSource<WatchFaceState>();
        using var cancellation = new CancellationTokenSource();
        var state = Face.GetStateAsync(cancellation.Token);
        var activation = Face.ActivateAsync(cancellation.Token);

        // Act
        await cancellation.CancelAsync();

        // Assert
        await Should.ThrowAsync<OperationCanceledException>(() => state.WaitAsync(Limit, TestContext.Current.CancellationToken));
        await Should.ThrowAsync<OperationCanceledException>(() => activation.WaitAsync(Limit, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Preview_RemembersTheFace_AndSaysThatItDrawsNone()
    {
        // Arrange
        var logger = new RecordingLoggerProvider();
        var face = Create(new FakeSimulatedWatch(), logger);

        // Act
        var before = await face.GetStateAsync(TestContext.Current.CancellationToken);
        var isActive = await face.ActivateAsync(TestContext.Current.CancellationToken);
        var after = await face.GetStateAsync(TestContext.Current.CancellationToken);

        // Assert
        before.ShouldBe(WatchFaceState.Installed);
        isActive.ShouldBeTrue();
        after.ShouldBe(WatchFaceState.Active);
        logger.Entries.ShouldHaveSingleItem().ToString()!.ShouldContain("Only a watch draws it.");
    }

    [Fact]
    public async Task AppleWatch_TakesNoFaces()
    {
        // Act
        var state = await Create(new FakeSimulatedWatch { IsAppleWatch = true }, new RecordingLoggerProvider()).GetStateAsync(TestContext.Current.CancellationToken);

        // Assert
        state.ShouldBe(WatchFaceState.NotSupported);
    }

    private IWatchFace Create(ISimulatedWatch watch, ILoggerProvider logger)
    {
        var builder = WatchiousApp.CreateBuilder();
        builder.Services.AddSingleton(watch);
        builder.Services.AddSingleton<IPermissions>(_permissions);
        builder.Services.AddLogging(logging => logging.AddProvider(logger));
        builder.AddWatchFace();
        return builder.Services.BuildServiceProvider().GetRequiredService<IWatchFace>();
    }

    private sealed class FakeWatch : IWatchFaceBackend
    {
        public List<string> Calls { get; } = [];

        public bool IsSupported { get; set; } = true;

        public WatchFaceState State { get; set; }

        public WatchFaceState Activated { get; set; } = WatchFaceState.Active;

        public TaskCompletionSource<WatchFaceState>? Answer { get; set; }

        public Task<WatchFaceState> GetStateAsync()
        {
            Calls.Add("state");
            return Answer?.Task ?? Task.FromResult(State);
        }

        public Task InstallAsync()
        {
            Calls.Add("install");
            State = WatchFaceState.Installed;
            return Task.CompletedTask;
        }

        public Task<WatchFaceState> ActivateAsync()
        {
            Calls.Add("activate");
            State = Activated;
            return Task.FromResult(State);
        }
    }
}
