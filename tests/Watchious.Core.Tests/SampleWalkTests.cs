using Shouldly;
using Watchious.Essentials;
using Watchious.Samples.Counter;
using Xunit;

namespace Watchious.Core.Tests;

// The sample's way of a walk.
public sealed class SampleWalkTests
{
    private readonly FakeGeolocation _geolocation = new();
    private readonly FakeAppLifecycle _lifecycle = new();
    private readonly FakeAmbientMode _ambientMode = new();

    [Fact]
    public async Task Positions_AddUp_AndCountWhatCameWithTheWristDown()
    {
        // Arrange
        using var walk = new WalkRecorder(_geolocation, _lifecycle, _ambientMode);
        await walk.StartAsync();

        // Act
        _geolocation.MoveTo(48);
        _lifecycle.ChangeTo(AppState.Background);
        _geolocation.MoveTo(48.001);
        _lifecycle.ChangeTo(AppState.Active);
        _ambientMode.IsAmbient = true;
        _geolocation.MoveTo(48.002);
        _ambientMode.IsAmbient = false;
        _geolocation.MoveTo(48.003);

        // Assert
        walk.Positions.Count.ShouldBe(4);
        walk.PositionsOffScreen.ShouldBe(2);
        walk.Kilometers.ShouldBe(0.3336, 0.0001);
        _geolocation.Request!.Background!.Route.ShouldBe("/walk");
    }

    [Fact]
    public async Task PositionThatMayBeFarOff_AddsNothing()
    {
        // Arrange
        using var walk = new WalkRecorder(_geolocation, _lifecycle, _ambientMode);
        await walk.StartAsync();

        // Act
        _geolocation.MoveTo(48);
        _geolocation.MoveTo(49, accuracy: 2000);

        // Assert
        walk.Positions.Count.ShouldBe(1);
        walk.Kilometers.ShouldBe(0);
    }

    [Fact]
    public async Task Start_BeginsAnew()
    {
        // Arrange
        using var walk = new WalkRecorder(_geolocation, _lifecycle, _ambientMode);
        await walk.StartAsync();
        _geolocation.MoveTo(48);
        _geolocation.MoveTo(48.001);
        walk.Stop();

        // Act
        await walk.StartAsync();
        _geolocation.MoveTo(48);

        // Assert
        walk.Positions.Count.ShouldBe(1);
        walk.Kilometers.ShouldBe(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EndedWalk_HearsNothingMore(bool isDisposed)
    {
        // Arrange
        var walk = new WalkRecorder(_geolocation, _lifecycle, _ambientMode);
        await walk.StartAsync();
        var changes = 0;

        // Act
        if (isDisposed)
        {
            walk.Dispose();
        }
        else
        {
            walk.Stop();
        }

        walk.Changed += (_, _) => changes++;
        _geolocation.MoveTo(48);
        _geolocation.Fail(GeolocationError.PositionUnavailable);

        // Assert
        walk.IsRunning.ShouldBeFalse();
        walk.Positions.ShouldBeEmpty();
        changes.ShouldBe(0);
        _geolocation.IsListeningForeground.ShouldBeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WalkThatDoesntStart_HearsNothing(bool isRefused)
    {
        // Arrange
        using var walk = new WalkRecorder(_geolocation, _lifecycle, _ambientMode);
        _geolocation.IsStarted = false;
        _geolocation.IsRefused = isRefused;

        // Act
        var isStarted = false;
        try
        {
            isStarted = await walk.StartAsync();
        }
        catch (PermissionException)
        {
        }

        _geolocation.MoveTo(48);

        // Assert
        isStarted.ShouldBeFalse();
        walk.IsRunning.ShouldBeFalse();
        walk.Positions.ShouldBeEmpty();
    }

    private sealed class FakeAmbientMode : IAmbientMode
    {
        public bool IsSupported => true;

        public bool IsAmbient { get; set; }

        public event EventHandler<AmbientModeChangedEventArgs>? AmbientModeChanged
        {
            add { }
            remove { }
        }

        public event EventHandler? AmbientTick
        {
            add { }
            remove { }
        }
    }

    private sealed class FakeGeolocation : IGeolocation
    {
        public event EventHandler<GeolocationLocationChangedEventArgs>? LocationChanged;

        public event EventHandler<GeolocationListeningFailedEventArgs>? ListeningFailed;

        public bool IsSupported => true;

        public bool HasGps => true;

        public bool IsListeningForeground { get; private set; }

        public bool IsStarted { get; set; } = true;

        public bool IsRefused { get; set; }

        public GeolocationListeningRequest? Request { get; private set; }

        public void MoveTo(double latitude, double accuracy = 5)
        {
            LocationChanged?.Invoke(this, new GeolocationLocationChangedEventArgs(new Location(latitude, 17, DateTimeOffset.UnixEpoch) { Accuracy = accuracy }));
        }

        public void Fail(GeolocationError error)
        {
            ListeningFailed?.Invoke(this, new GeolocationListeningFailedEventArgs(error));
        }

        public Task<Location?> GetLastKnownLocationAsync()
        {
            return Task.FromResult<Location?>(null);
        }

        public Task<Location?> GetLocationAsync(GeolocationRequest? request = null, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<Location?>(null);
        }

        public Task<bool> StartListeningForegroundAsync(GeolocationListeningRequest request)
        {
            if (IsRefused)
            {
                throw new PermissionException("The user didn't allow location.");
            }

            Request = request;
            IsListeningForeground = IsStarted;
            return Task.FromResult(IsStarted);
        }

        public void StopListeningForeground()
        {
            IsListeningForeground = false;
        }
    }
}
