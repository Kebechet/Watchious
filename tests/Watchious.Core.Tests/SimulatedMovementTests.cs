using System.Numerics;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Essentials;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

// The walk of the simulated watch's user, and what the location, the steps and the sensors tell of it.
public sealed class SimulatedMovementTests : IDisposable
{
    // To the north, a kilometre and up 10 m, and then a kilometre to the east.
    private const string NorthEast = """
        <gpx xmlns="http://www.topografix.com/GPX/1/1"><trk><trkseg>
          <trkpt lat="0" lon="0"><ele>100</ele></trkpt>
          <trkpt lat="0.0089932" lon="0"><ele>110</ele></trkpt>
          <trkpt lat="0.0089932" lon="0"><ele>110</ele></trkpt>
          <trkpt lat="0.0089932" lon="0.0089932"></trkpt>
        </trkseg></trk></gpx>
        """;

    private readonly ManualClock _clock = new();
    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-routes").FullName;
    private readonly List<ServiceProvider> _providers = [];

    public void Dispose()
    {
        _providers.ForEach(provider => provider.Dispose());
        Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData(0, 0, 0, 100, 0)]
    [InlineData(500, 0.0044966, 0, 105, 0)]
    [InlineData(1500, 0.0089932, 0.0044966, 55, 90)]
    [InlineData(2500, 0.0089932, 0.0044966, 55, 270)]
    [InlineData(3500, 0.0044966, 0, 105, 180)]
    [InlineData(4500, 0.0044966, 0, 105, 0)]
    public void Route_WithTwoEnds_GoesThereAndBack(double distance, double latitude, double longitude, double altitude, double course)
    {
        // Arrange
        var route = PreviewRoute.Read(new MemoryStream(Encoding.UTF8.GetBytes(NorthEast)));

        // Act
        var position = route.At(distance);

        // Assert
        route.Length.ShouldBe(2000, 0.1);
        position.Point.Latitude.ShouldBe(latitude, 1e-6);
        position.Point.Longitude.ShouldBe(longitude, 1e-6);
        position.Point.Altitude.ShouldBe(altitude, 0.02);
        position.Course.ShouldBe(course, 0.01);
    }

    [Fact]
    public void Route_ThatEndsWhereItStarts_GoesRound()
    {
        // Arrange
        var route = PreviewRoute.BuiltIn;

        // Act
        var start = route.At(0);
        var half = route.At(route.Length / 2);
        var round = route.At(route.Length + 0.001);

        // Assert
        route.Length.ShouldBe(1000, 2);
        round.Point.Latitude.ShouldBe(start.Point.Latitude, 1e-6);
        round.Course.ShouldBe(start.Course, 0.1);
        half.Point.Latitude.ShouldBeLessThan(start.Point.Latitude);
    }

    [Fact]
    public void Route_AcrossThe180thMeridian_TakesTheShortWay()
    {
        // Arrange
        var route = new PreviewRoute([new RoutePoint(0, 179.99, 0), new RoutePoint(0, -179.99, 0)]);

        // Act
        var position = route.At(route.Length * 0.75);

        // Assert
        route.Length.ShouldBe(2224, 1);
        position.Point.Longitude.ShouldBe(-179.995, 1e-6);
        position.Course.ShouldBe(90, 0.01);
    }

    [Theory]
    [InlineData("<gpx><rte><rtept lat='48.1' lon='17.1'/></rte></gpx>", null)]
    [InlineData("<gpx><wpt lat='48.1' lon='17.1'/></gpx>", "no track")]
    [InlineData("<gpx><trkpt lat='91' lon='17.1'/></gpx>", "\"91\"")]
    [InlineData("<gpx><trkpt lon='17.1'/></gpx>", "latitude")]
    [InlineData("a route", "")]
    public void Route_ThatCantBeRead_IsTheBuiltInOne_AndTheLogSaysWhy(string gpx, string? problem)
    {
        // Arrange
        var log = new RecordingLoggerProvider();
        File.WriteAllText(Path.Combine(_folder, "run.gpx"), gpx);

        // Act
        var route = new PreviewRoutes(_folder).Load("run", log.CreateLogger("test"));

        // Assert
        if (problem is null)
        {
            route.At(100).Point.ShouldBe(new RoutePoint(48.1, 17.1, 0));
            log.Entries.ShouldBeEmpty();
        }
        else
        {
            route.ShouldBeSameAs(PreviewRoute.BuiltIn);
            log.Entries.ShouldHaveSingleItem().Message.ShouldContain(problem);
        }
    }

    [Fact]
    public void Routes_OfTheApp_AreInThePagesList_TheFirstOnePicked()
    {
        // Arrange
        File.WriteAllText(Path.Combine(_folder, "run.gpx"), NorthEast);
        File.WriteAllText(Path.Combine(_folder, "Bike & hike.gpx"), "<gpx><trkpt lat='1' lon='2'/></gpx>");
        File.WriteAllText(Path.Combine(_folder, "phone.json"), "{}");
        var log = new RecordingLoggerProvider().CreateLogger("test");
        var routes = new PreviewRoutes(_folder);

        // Act
        var html = PageResources.ReadWithSimulation("index.html", routes);

        // Assert
        html.ShouldContain("""
            <option value="" selected>Bike &amp; hike</option>
            <option value="run">run</option>
            <option value="Built-in">Built-in</option>
            """.ReplaceLineEndings("\n"));
        routes.Load("", log).At(0).Point.Longitude.ShouldBe(2);
        routes.Load("gone", log).At(0).Point.Longitude.ShouldBe(2);
        routes.Load("run", log).Length.ShouldBe(2000, 0.1);
        routes.Load("Built-in", log).ShouldBeSameAs(PreviewRoute.BuiltIn);
        new PreviewRoutes(Path.Combine(_folder, "none")).ToOptions().ShouldBe("""<option value="" selected>Built-in</option>""");
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(5, 83.3, 110)]
    [InlineData(10, 166.7, 165)]
    [InlineData(25, 416.7, 0)]
    public void Movement_FollowsTheSpeedOnThePage(int speed, double metersInAMinute, double stepsInAMinute)
    {
        // Arrange
        var watch = new PreviewWatch(PreviewPlatform.WearOS) { Settings = new() { Speed = speed } };
        using var movement = new SimulatedMovement(watch, new RecordingLoggerProvider().CreateLogger("test"), _clock);

        // Act
        _clock.Advance(TimeSpan.FromMinutes(1));
        var walked = movement.Read();
        watch.Settings = watch.Settings with { Speed = 0 };
        _clock.Advance(TimeSpan.FromMinutes(1));
        var stood = movement.Read();

        // Assert
        walked.Distance.ShouldBe(metersInAMinute, 0.1);
        walked.Steps.ShouldBe(stepsInAMinute, 0.01);
        stood.Distance.ShouldBe(walked.Distance);
        stood.Steps.ShouldBe(walked.Steps);
    }

    [Fact]
    public async Task Listening_FollowsTheRoute_OncePerSecond_UntilItStops()
    {
        // Arrange
        var watch = CreateWatch(new() { Speed = 36 });
        var geolocation = CreatePreview(watch).GetRequiredService<IGeolocation>();
        var seen = new List<Location>();
        geolocation.LocationChanged += (_, e) => seen.Add(e.Location);

        // Act
        await geolocation.StartListeningForegroundAsync(new GeolocationListeningRequest { MinimumTime = TimeSpan.Zero, DesiredAccuracy = GeolocationAccuracy.Best });
        for (var second = 0; second < 3; second++)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
        }

        geolocation.StopListeningForeground();
        _clock.Advance(TimeSpan.FromSeconds(1));

        // Assert
        seen.Count.ShouldBe(3);
        geolocation.IsListeningForeground.ShouldBeFalse();
        seen[2].ShouldSatisfyAllConditions(
            location => (location.Latitude * 111195).ShouldBe(30, 0.1),
            location => location.Speed.ShouldBe(10),
            location => location.Course.ShouldBe(0),
            location => location.Accuracy.ShouldBe(5),
            location => location.Altitude!.Value.ShouldBe(100.3, 0.01),
            location => location.Timestamp.ShouldBe(_clock.Start.AddSeconds(3)));
    }

    [Fact]
    public async Task Position_ThatIsntFound_FailsOnce_AndComesBack()
    {
        // Arrange
        var watch = CreateWatch(new() { Speed = 0 });
        var geolocation = CreatePreview(watch).GetRequiredService<IGeolocation>();
        var seen = new List<string>();
        geolocation.LocationChanged += (_, e) => seen.Add($"at {e.Location.Latitude}, course {e.Location.Course?.ToString() ?? "none"}");
        geolocation.ListeningFailed += (_, e) => seen.Add(e.Error.ToString());
        await geolocation.StartListeningForegroundAsync(new GeolocationListeningRequest());

        // Act
        Set(watch.Settings with { IsPositionFound = false });
        Set(watch.Settings);
        Set(watch.Settings with { IsPositionFound = true });
        Set(watch.Settings with { PermissionAnswer = PermissionStatus.Denied });

        // Assert
        seen.ShouldBe(["PositionUnavailable", "at 0, course none", "Unauthorized"]);

        void Set(PreviewSettings settings)
        {
            watch.Settings = settings;
            _clock.Advance(TimeSpan.FromSeconds(1));
        }
    }

    [Fact]
    public async Task GetLocation_WithoutAPosition_IsNullWhenTheTimeIsOver()
    {
        // Arrange
        var watch = CreateWatch(new() { IsPositionFound = false });
        var geolocation = CreatePreview(watch).GetRequiredService<IGeolocation>();

        // Act
        var request = geolocation.GetLocationAsync(new GeolocationRequest { Timeout = TimeSpan.Zero }, TestContext.Current.CancellationToken);
        var lastKnown = await geolocation.GetLastKnownLocationAsync();

        // Assert
        (await request).ShouldBeNull();
        lastKnown.ShouldBeNull();
    }

    [Theory]
    [InlineData(PermissionStatus.Denied, typeof(PermissionException))]
    [InlineData(PermissionStatus.Restricted, typeof(PermissionException))]
    [InlineData(PermissionStatus.Disabled, typeof(FeatureNotEnabledException))]
    public async Task GetLocation_ThatTheUserRefuses_Throws(PermissionStatus answer, Type exception)
    {
        // Arrange
        var geolocation = CreatePreview(CreateWatch(new() { PermissionAnswer = answer })).GetRequiredService<IGeolocation>();

        // Act
        var locate = () => geolocation.GetLocationAsync();

        // Assert
        (await locate.ShouldThrowAsync(exception)).ShouldBeOfType(exception);
    }

    [Fact]
    public async Task GetLocation_WithAnApproximatePermission_IsKilometresOff()
    {
        // Arrange
        File.WriteAllText(Path.Combine(_folder, "run.gpx"), "<gpx><trkpt lat='48.1486' lon='17.1077'/></gpx>");
        var watch = new PreviewWatch(PreviewPlatform.WearOS) { Settings = new() { PermissionAnswer = PermissionStatus.Limited }, Routes = new PreviewRoutes(_folder) };
        var geolocation = CreatePreview(watch).GetRequiredService<IGeolocation>();

        // Act
        var location = await geolocation.GetLocationAsync(cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        location.ShouldNotBeNull();
        location.Latitude.ShouldBe(48.14, 1e-9);
        location.Longitude.ShouldBe(17.1, 1e-9);
        location.Accuracy.ShouldBe(2000);
        location.Speed.ShouldBeNull();
    }

    [Fact]
    public async Task Pedometer_CountsTheStepsSinceItsStart()
    {
        // Arrange
        var watch = CreateWatch(new() { Speed = 6 });
        var pedometer = CreatePreview(watch).GetRequiredService<IPedometer>();
        var seen = new List<long>();
        pedometer.ReadingChanged += (_, e) => seen.Add(e.Reading.NumberOfSteps);
        _clock.Advance(TimeSpan.FromMinutes(1));

        // Act
        await pedometer.StartAsync();
        var startAgain = () => pedometer.StartAsync();
        await startAgain.ShouldThrowAsync<InvalidOperationException>();
        _clock.Advance(TimeSpan.FromSeconds(1));
        _clock.Advance(TimeSpan.FromSeconds(1));
        watch.Settings = watch.Settings with { Speed = 0 };
        _clock.Advance(TimeSpan.FromSeconds(1));
        pedometer.Stop();
        watch.Settings = watch.Settings with { Speed = 6 };
        _clock.Advance(TimeSpan.FromSeconds(5));

        // Assert
        seen.ShouldBe([2, 4]);
        pedometer.IsMonitoring.ShouldBeFalse();
    }

    [Theory]
    [InlineData(SensorSpeed.Default, 5)]
    [InlineData(SensorSpeed.UI, 16)]
    [InlineData(SensorSpeed.Game, 50)]
    [InlineData(SensorSpeed.Fastest, 100)]
    public void Sensor_ReportsAsOftenAsAsked(SensorSpeed speed, int readings)
    {
        // Arrange
        var accelerometer = CreatePreview(CreateWatch(new())).GetRequiredService<IAccelerometer>();
        var count = 0;
        accelerometer.ReadingChanged += (_, _) => count++;

        // Act
        accelerometer.Start(speed);
        for (var time = 0; time < 1000; time += 10)
        {
            _clock.Advance(TimeSpan.FromMilliseconds(10));
        }

        // Assert
        count.ShouldBe(readings);
        Should.Throw<InvalidOperationException>(() => accelerometer.Start(speed));
    }

    [Fact]
    public void Sensors_OfAWatchThatLiesStill_TellGravityAndNorth()
    {
        // Arrange
        var movement = new Movement(TimeSpan.Zero, 0, 0, 0, 0, 60, new RoutePosition(new RoutePoint(0, 0, 0), 90));

        // Act
        var acceleration = SimulatedWrist.Acceleration(movement);
        var magnetism = SimulatedWrist.Magnetism(movement);
        var up = Vector3.Transform(Vector3.UnitY, SimulatedWrist.Orientation(movement));

        // Assert
        acceleration.Z.ShouldBe(1, 0.01);
        acceleration.Length().ShouldBe(1.005f, 1e-4);
        // The top of a watch that points east, with north on its left.
        up.X.ShouldBe(1, 0.001);
        magnetism.X.ShouldBe(-20, 0.5);
        SimulatedWrist.Pressure(movement).ShouldBe(1013.25, 0.01);
    }

    [Fact]
    public void Gyroscope_AddsUpToTheTurnBetweenTwoOrientations()
    {
        // Arrange
        const double cadence = 120;
        var start = new Movement(TimeSpan.Zero, 0, 1.4, 0.2, cadence, 100, default);
        var step = TimeSpan.FromMilliseconds(5);
        var orientation = SimulatedWrist.Orientation(start);

        // Act
        var movement = start;
        for (var i = 0; i < 40; i++)
        {
            var velocity = SimulatedWrist.AngularVelocity(movement);
            orientation *= Quaternion.CreateFromAxisAngle(Vector3.Normalize(velocity), velocity.Length() * (float)step.TotalSeconds);
            movement = movement with { Time = movement.Time + step, Steps = movement.Steps + cadence * step.TotalMinutes };
        }

        // Assert
        Math.Abs(Quaternion.Dot(orientation, SimulatedWrist.Orientation(movement))).ShouldBe(1, 1e-4);
    }

    [Fact]
    public void Magnetometer_IsOnlyOnWearOS()
    {
        // Arrange
        var magnetometer = CreatePreview(new PreviewWatch(PreviewPlatform.watchOS)).GetRequiredService<IMagnetometer>();

        // Act & Assert
        magnetometer.IsSupported.ShouldBeFalse();
        Should.Throw<FeatureNotSupportedException>(() => magnetometer.Start(SensorSpeed.UI));
    }

    private PreviewWatch CreateWatch(PreviewSettings settings)
    {
        File.WriteAllText(Path.Combine(_folder, "run.gpx"), NorthEast);
        return new PreviewWatch(PreviewPlatform.WearOS) { Settings = settings, Routes = new PreviewRoutes(_folder) };
    }

    private ServiceProvider CreatePreview(PreviewWatch watch)
    {
        var services = new ServiceCollection();
        services.AddSingleton(TestWatchEvents.Unguarded);
        services.AddSingleton<TimeProvider>(_clock);
        PreviewEssentials.AddTo(services, watch);
        services.AddLogging(logging => logging.ClearProviders());
        var provider = services.BuildServiceProvider();
        _providers.Add(provider);
        return provider;
    }
}
