using Kebechet.Types.Health.Enums;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Essentials;
using Watchious.Health;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class WorkoutRouteTests : IDisposable
{
    private static readonly WorkoutOptions WithRoute = new() { RecordRoute = true };

    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-route").FullName;
    private readonly DateTimeOffset _start = DateTimeOffset.UtcNow;
    private readonly FakeHealthBackend _backend = new();
    private readonly RouteFiles _routes;

    public WorkoutRouteTests()
    {
        _routes = new RouteFiles(Path.Combine(_folder, "routes"));
    }

    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        Directory.Delete(_folder, true);
    }

    [Fact]
    public async Task EndedWorkout_HasItsRoute()
    {
        // Arrange
        var endedWorkouts = CreateEndedWorkouts();
        using var health = HealthTests.CreateHealth(_backend, new MemoryWorkoutStore(), endedWorkouts: endedWorkouts, routes: _routes);
        var ended = new TaskCompletionSource<WorkoutEndedEventArgs>();
        health.WorkoutEnded += (_, args) => ended.TrySetResult(args);
        await health.Start(ActivityType.Running, options: WithRoute);
        _backend.SendLocations(At(1), At(2));
        _backend.SendLocations(At(3));

        // Act
        await health.End();

        // Assert
        var args = await ended.Task.WaitAsync(TimeSpan.FromSeconds(5), TestToken);
        args.Route.ShouldBe([At(1), At(2), At(3)]);
        await endedWorkouts.DeliverAsync();
        Directory.GetFiles(Path.Combine(_folder, "routes")).ShouldBeEmpty();
    }

    [Fact]
    public async Task EndedWorkoutThatNobodyTook_HasItsRouteAfterARestart()
    {
        // Arrange
        using (var health = HealthTests.CreateHealth(_backend, new MemoryWorkoutStore(), endedWorkouts: CreateEndedWorkouts(), routes: _routes))
        {
            await health.Start(ActivityType.Running, options: WithRoute);
            _backend.SendLocations(At(1), At(2));
            _backend.EndFromThePlatform();
        }

        // Act
        var restarted = CreateEndedWorkouts();
        var ended = new TaskCompletionSource<WorkoutEndedEventArgs>();
        restarted.Ended += (_, args) => ended.TrySetResult(args);

        // Assert
        var args = await ended.Task.WaitAsync(TimeSpan.FromSeconds(5), TestToken);
        args.Route.ShouldBe([At(1), At(2)]);
        await restarted.DeliverAsync();
        Directory.GetFiles(Path.Combine(_folder, "routes")).ShouldBeEmpty();
    }

    [Fact]
    public async Task RestartedApp_GoesOnWithTheRoute()
    {
        // Arrange
        var store = new MemoryWorkoutStore();
        using (var health = HealthTests.CreateHealth(_backend, store, routes: _routes))
        {
            await health.Start(ActivityType.Running, options: WithRoute);
            _backend.SendLocations(At(1), At(2));
        }

        // Act
        var backend = new FakeHealthBackend { IsStillRunning = true };
        using var restarted = HealthTests.CreateHealth(backend, store, routes: _routes);
        await restarted.GetActive();
        // The watch gives again what it doesn't know to have arrived.
        backend.SendLocations(At(2), At(3));

        // Assert
        var route = await restarted.GetRoute();
        backend.Calls.ShouldContain("recover with route");
        route.ShouldBe([At(1), At(2), At(3)]);
    }

    [Fact]
    public async Task Route_LeavesOutWhatIsNoPartOfIt()
    {
        // Arrange
        using var health = HealthTests.CreateHealth(_backend, new MemoryWorkoutStore(), routes: _routes);
        var received = new List<Location>();
        health.LocationReceived += (_, location) => received.Add(location);
        await health.Start(ActivityType.Running, options: WithRoute);

        // Act
        _backend.SendLocations(At(-30), At(1), At(2) with { Accuracy = 51 }, At(3) with { Accuracy = null });

        // Assert
        var route = await health.GetRoute();
        route.ShouldBe([At(1), At(3) with { Accuracy = null }]);
        received.ShouldBe(route);
    }

    [Fact]
    public async Task Route_LeavesOutThePausesAlsoWhenThePositionsComeLater()
    {
        // Arrange
        using var health = HealthTests.CreateHealth(_backend, new MemoryWorkoutStore(), routes: _routes);
        await health.Start(ActivityType.Running, options: WithRoute);

        // Act
        _backend.ReportState(WorkoutSessionState.Paused, At(3).Timestamp);
        _backend.SendLocations(At(1), At(2), At(4));
        _backend.ReportState(WorkoutSessionState.Running, At(6).Timestamp);
        _backend.SendLocations(At(5), At(7));

        // Assert
        var route = await health.GetRoute();
        route.ShouldBe([At(1), At(2), At(7)]);
    }

    [Fact]
    public async Task UnsubscribedPage_GetsNoMorePositions()
    {
        // Arrange
        using var health = HealthTests.CreateHealth(_backend, new MemoryWorkoutStore(), routes: _routes);
        var received = new List<Location>();
        void OnLocation(object? sender, Location location) => received.Add(location);
        health.LocationReceived += OnLocation;
        await health.Start(ActivityType.Running, options: WithRoute);
        _backend.SendLocations(At(1));

        // Act
        health.LocationReceived -= OnLocation;
        _backend.SendLocations(At(2));

        // Assert
        received.ShouldBe([At(1)]);
    }

    [Fact]
    public async Task DisposedService_TakesNoMorePositions()
    {
        // Arrange
        var health = HealthTests.CreateHealth(_backend, new MemoryWorkoutStore(), routes: _routes);
        await health.Start(ActivityType.Running, options: WithRoute);

        // Act
        health.Dispose();

        // Assert
        _backend.LocationsReceived.ShouldBeNull();
    }

    [Fact]
    public async Task NextWorkout_StartsWithAnEmptyRoute()
    {
        // Arrange
        using var health = HealthTests.CreateHealth(_backend, new MemoryWorkoutStore(), routes: _routes);
        await health.Start(ActivityType.Running, options: WithRoute);
        _backend.SendLocations(At(1));
        await health.End();
        var routeBetween = await health.GetRoute();

        // Act
        await health.Start(ActivityType.Running);

        // Assert
        var route = await health.GetRoute();
        routeBetween.ShouldBeEmpty();
        route.ShouldBeEmpty();
    }

    [Fact]
    public async Task EndedWorkoutThatOnlyEndReturns_LeavesNoFile()
    {
        // Arrange
        using var health = HealthTests.CreateHealth(_backend, new MemoryWorkoutStore(), endedWorkouts: CreateEndedWorkouts(), routes: _routes);
        await health.Start(ActivityType.Running, options: WithRoute);
        _backend.SendLocations(At(1));

        // Act
        await health.End();

        // Assert
        Directory.GetFiles(Path.Combine(_folder, "routes")).ShouldBeEmpty();
    }

    [Fact]
    public async Task RouteOfAWorkoutIndoors_IsRefused()
    {
        // Arrange
        using var health = HealthTests.CreateHealth(_backend);

        // Act + Assert
        await Should.ThrowAsync<ArgumentException>(() => health.Start(ActivityType.Running, options: WithRoute with { Place = WorkoutPlace.Indoor }));
        await Should.ThrowAsync<ArgumentException>(() => health.Start(ActivityType.Swimming, options: WithRoute with { Swim = Swim.Pool(25) }));
        _backend.Calls.ShouldBeEmpty();
    }

    [Fact]
    public void RouteFile_KeepsEveryValueAndSurvivesAnUnfinishedWrite()
    {
        // Arrange
        Location[] locations =
        [
            new(48.1486, 17.1077, _start) { Altitude = 140.5, Accuracy = 4, VerticalAccuracy = 6, Speed = 2.8, Course = 271 },
            new(-33.8568, -151.2153, _start.AddMilliseconds(1500)),
        ];
        _routes.Write("run", 0, [locations[0]]);
        File.AppendAllText(Path.Combine(_folder, "routes", "run.route"), "half of a position");

        // Act
        var afterTheCrash = _routes.Load("run");
        _routes.Write("run", 1, [locations[1]]);

        // Assert
        var loaded = _routes.Load("run");
        afterTheCrash.ShouldBe(Rounded(locations[..1]));
        loaded.ShouldBe(Rounded(locations));
        _routes.Load("another").ShouldBeEmpty();
    }

    // A watch gives milliseconds, and so does the file.
    private static IEnumerable<Location> Rounded(IEnumerable<Location> locations)
    {
        return locations.Select(location => location with { Timestamp = DateTimeOffset.FromUnixTimeMilliseconds(location.Timestamp.ToUnixTimeMilliseconds()) });
    }

    private EndedWorkouts CreateEndedWorkouts()
    {
        return new EndedWorkouts(new ServiceCollection().BuildServiceProvider(), TestWatchEvents.Unguarded, Path.Combine(_folder, "ended.json"), _routes);
    }

    private Location At(double seconds)
    {
        var time = DateTimeOffset.FromUnixTimeMilliseconds(_start.ToUnixTimeMilliseconds()).AddSeconds(seconds);
        return new Location(48.1486 + seconds / 10000, 17.1077, time) { Accuracy = 5 };
    }
}
