using System.Numerics;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Essentials;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

// The sensors, the position and the permissions of the watch that a live host runs on.
public sealed class LiveSensorTests : IDisposable
{
    private const string Fine = "android.permission.ACCESS_FINE_LOCATION";
    private const string Coarse = "android.permission.ACCESS_COARSE_LOCATION";
    private const string Background = "android.permission.ACCESS_BACKGROUND_LOCATION";
    private const string Activity = "android.permission.ACTIVITY_RECOGNITION";

    private readonly ManualClock _clock = new();
    private readonly List<JsonElement> _calls = [];
    private readonly List<ServiceProvider> _providers = [];
    // What the user has answered, by Android's names.
    private readonly Dictionary<string, string> _statuses = [];
    private LiveWatch? _live;
    private bool _answerQuestions;
    private int _applesAnswer;
    private string? _location;
    private string _listeningAnswer = "\"result\": true";

    public void Dispose()
    {
        foreach (var provider in _providers)
        {
            provider.Dispose();
        }

        if (_live is not null)
        {
            _live.Called -= OnCalled;
        }
    }

    [Fact]
    public void Sensor_GivesTheWatchsReadings_UntilItStops()
    {
        // Arrange
        var accelerometer = Create(PreviewPlatform.WearOS, isVirtual: false, "Accelerometer").GetRequiredService<IAccelerometer>();
        var readings = new List<Vector3>();
        accelerometer.ReadingChanged += (_, e) => readings.Add(e.Reading.Acceleration);

        // Act
        accelerometer.Start(SensorSpeed.Game);
        Say("""{"readings": {"Accelerometer": [0.5, -1, 0.25], "Gyroscope": [9, 9, 9]}}""");
        accelerometer.Stop();
        Say("""{"readings": {"Accelerometer": [1, 1, 1]}}""");
        _clock.Advance(TimeSpan.FromSeconds(1));

        // Assert
        readings.ShouldBe([new Vector3(0.5f, -1, 0.25f)]);
        accelerometer.IsMonitoring.ShouldBeFalse();
        Texts().ShouldBe([
            """{"call":"sensors.start","arguments":{"sensor":"Accelerometer","speed":"Game"}}""",
            """{"call":"sensors.stop","arguments":{"sensor":"Accelerometer"}}""",
        ]);
    }

    [Fact]
    public void Sensors_KnowTheirNumbers()
    {
        // Arrange
        string[] sensors = ["Gyroscope", "Magnetometer", "Compass", "Barometer", "OrientationSensor", "DeviceMotion"];
        var watch = Create(PreviewPlatform.WearOS, isVirtual: false, sensors);
        var seen = new List<object>();
        var gyroscope = watch.GetRequiredService<IGyroscope>();
        gyroscope.ReadingChanged += (_, e) => seen.Add(e.Reading.AngularVelocity);
        var magnetometer = watch.GetRequiredService<IMagnetometer>();
        magnetometer.ReadingChanged += (_, e) => seen.Add(e.Reading.MagneticField);
        var compass = watch.GetRequiredService<ICompass>();
        compass.ReadingChanged += (_, e) => seen.Add(e.Reading.HeadingMagneticNorth);
        var barometer = watch.GetRequiredService<IBarometer>();
        barometer.ReadingChanged += (_, e) => seen.Add(e.Reading.PressureInHectopascals);
        var orientation = watch.GetRequiredService<IOrientationSensor>();
        orientation.ReadingChanged += (_, e) => seen.Add(e.Reading.Orientation);
        var motion = watch.GetRequiredService<IDeviceMotion>();
        motion.ReadingChanged += (_, e) => seen.Add(e.Reading);

        // Act
        gyroscope.Start(SensorSpeed.UI);
        magnetometer.Start(SensorSpeed.UI);
        compass.Start(SensorSpeed.UI);
        barometer.Start(SensorSpeed.UI);
        orientation.Start(SensorSpeed.UI);
        motion.Start(SensorSpeed.UI);
        Say("""{"readings": {"Gyroscope": [1, 2, 3], "Magnetometer": [4, 5, 6], "Compass": [270.5], "Barometer": [1013.25], "OrientationSensor": [0, 0, 1, 0], "DeviceMotion": [0, 0, 1, 2, 3, 4]}}""");

        // Assert
        seen.ShouldBe([new Vector3(1, 2, 3), new Vector3(4, 5, 6), 270.5, 1013.25, new Quaternion(0, 0, 1, 0), new DeviceMotionData(new Vector3(0, 0, 1), new Vector3(2, 3, 4))]);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Sensor_ThatIsMissing_IsSimulatedOnlyForAnEmulator(bool isVirtual, bool isSupported)
    {
        // Arrange
        var barometer = Create(PreviewPlatform.WearOS, isVirtual, "Accelerometer").GetRequiredService<IBarometer>();

        // Act
        var start = () => barometer.Start(SensorSpeed.UI);

        // Assert
        barometer.IsSupported.ShouldBe(isSupported);
        if (isSupported)
        {
            start.ShouldNotThrow();
        }
        else
        {
            start.ShouldThrow<FeatureNotSupportedException>().Message.ShouldContain("Barometer");
        }

        _calls.ShouldBeEmpty();
    }

    [Fact]
    public void Sensor_FollowsThePagesSwitch_WhileItIsOn()
    {
        // Arrange
        var provider = Create(PreviewPlatform.WearOS, isVirtual: false, "Accelerometer");
        var watch = provider.GetRequiredService<PreviewWatch>();
        var accelerometer = provider.GetRequiredService<IAccelerometer>();
        var count = 0;
        accelerometer.ReadingChanged += (_, _) => count++;
        accelerometer.Start(SensorSpeed.UI);

        // Act
        watch.Settings = watch.Settings with { IsSimulated = true };
        _clock.Advance(TimeSpan.FromMilliseconds(60));
        var whileSimulated = count;
        watch.Settings = watch.Settings with { IsSimulated = false };
        _clock.Advance(TimeSpan.FromMilliseconds(60));
        var withoutAReading = count;
        Say("""{"readings": {"Accelerometer": [0, 0, 1]}}""");

        // Assert
        whileSimulated.ShouldBe(1);
        withoutAReading.ShouldBe(1);
        count.ShouldBe(2);
        Names().ShouldBe(["sensors.start", "sensors.stop", "sensors.start"]);
    }

    [Fact]
    public async Task Pedometer_CountsOn_WhenThePageSwitches()
    {
        // Arrange
        var provider = Create(PreviewPlatform.WearOS, isVirtual: false, "Pedometer", Activity);
        _statuses[Activity] = "Granted";
        var watch = provider.GetRequiredService<PreviewWatch>();
        var pedometer = provider.GetRequiredService<IPedometer>();
        var counts = new List<long>();
        pedometer.ReadingChanged += (_, e) => counts.Add(e.Reading.NumberOfSteps);

        // Act
        await pedometer.StartAsync();
        Say("""{"readings": {"Pedometer": [0]}}""");
        Say("""{"readings": {"Pedometer": [7]}}""");
        watch.Settings = watch.Settings with { IsSimulated = true, Speed = 0 };
        _clock.Advance(TimeSpan.FromSeconds(3));
        watch.Settings = watch.Settings with { IsSimulated = false };
        Say("""{"readings": {"Pedometer": [2]}}""");

        // Assert
        counts.ShouldBe([7, 9]);
    }

    [Fact]
    public async Task WalkOfAnAppleWatch_GoesOn_WhenThePageSwitches()
    {
        // Arrange
        _applesAnswer = 3;
        var provider = Create(PreviewPlatform.watchOS, isVirtual: false, "Pedometer", "Altimeter", "Permissions.Motion");
        var watch = provider.GetRequiredService<PreviewWatch>();
        var pedometer = provider.GetRequiredService<IPedometer>();
        var altimeter = provider.GetRequiredService<IAltimeter>();
        var walks = new List<(long, double?, int?, int?)>();
        var heights = new List<double>();
        pedometer.ReadingChanged += (_, e) => walks.Add((e.Reading.NumberOfSteps, e.Reading.Distance, e.Reading.FloorsAscended, e.Reading.FloorsDescended));
        altimeter.ReadingChanged += (_, e) => heights.Add(e.Reading.RelativeAltitude);

        // Act
        await pedometer.StartAsync();
        await altimeter.StartAsync();
        Say("""{"readings": {"Pedometer": [12, 9.5, 1, 2, null, null, null], "Altimeter": [3.25, null, null]}}""");
        watch.Settings = watch.Settings with { IsSimulated = true, Speed = 0 };
        _clock.Advance(TimeSpan.FromSeconds(1));
        watch.Settings = watch.Settings with { IsSimulated = false };
        Say("""{"readings": {"Pedometer": [2, 1.5, 3, 4, null, null, null], "Altimeter": [-1, null, null]}}""");

        // Assert
        walks.ShouldBe([(12, 9.5, 1, 2), (12, 9.5, 1, 2), (14, 11, 4, 6)]);
        heights.ShouldBe([3.25, 3.25, 2.25]);
    }

    // The bits of watchious_pedometer_metrics.
    [Theory]
    [InlineData(0, "")]
    [InlineData(1, "Steps")]
    [InlineData(0b11010, "Distance,Cadence,Speed")]
    [InlineData(0b11111, "Steps,Distance,Floors,Cadence,Speed")]
    public void PedometerMetrics_AreTheBitsOfTheHost(int bits, string metrics)
    {
        // Act
        var names = string.Join(',', SensorNumbers.ToPedometerMetrics(bits));

        // Assert
        names.ShouldBe(metrics);
    }

    // The numbers of platforms/watchOS/Host/Sensors.swift: Core Motion counts steps in a second and tells the pace in seconds for a metre.
    [Fact]
    public async Task Pedometer_OfAnAppleWatch_ReadsItsNumbers()
    {
        // Arrange
        _applesAnswer = 3;
        var pedometer = Create(PreviewPlatform.watchOS, isVirtual: false, "Pedometer", "Pedometer.Steps", "Pedometer.Distance", "Pedometer.Cadence", "Permissions.Motion")
            .GetRequiredService<IPedometer>();
        var seen = new List<PedometerData>();
        pedometer.ReadingChanged += (_, e) => seen.Add(e.Reading);

        // Act
        await pedometer.StartAsync();
        Say("""{"readings": {"Pedometer": [12, 9.5, 1, 2, 1.5, 0.5, 0.625]}}""");
        Say("""{"readings": {"Pedometer": [13, null, null, null, null, null, null]}}""");

        // Assert
        pedometer.Metrics.ShouldBe([PedometerMetric.Steps, PedometerMetric.Distance, PedometerMetric.Cadence]);
        seen.ShouldBe([
            new PedometerData(12) { Distance = 9.5, FloorsAscended = 1, FloorsDescended = 2, Cadence = 90, Speed = 2, AverageSpeed = 1.6 },
            new PedometerData(13),
        ]);
    }

    [Fact]
    public async Task Altimeter_OfAnAppleWatch_ReadsItsNumbers()
    {
        // Arrange
        _applesAnswer = 3;
        var altimeter = Create(PreviewPlatform.watchOS, isVirtual: false, "Altimeter", "Permissions.Motion").GetRequiredService<IAltimeter>();
        var seen = new List<AltimeterData>();
        altimeter.ReadingChanged += (_, e) => seen.Add(e.Reading);

        // Act
        await altimeter.StartAsync();
        Say("""{"readings": {"Altimeter": [0, null, null]}}""");
        Say("""{"readings": {"Altimeter": [3.25, 151.5, 4]}}""");

        // Assert
        seen.ShouldBe([new AltimeterData(0), new AltimeterData(3.25) { Altitude = 151.5, Accuracy = 4 }]);
    }

    // Its numbers are the air pressure.
    [Fact]
    public async Task Altimeter_OfAWearOSWatch_MakesTheHeightOfThePressure()
    {
        // Arrange
        var altimeter = Create(PreviewPlatform.WearOS, isVirtual: false, "Altimeter").GetRequiredService<IAltimeter>();
        var seen = new List<double>();
        altimeter.ReadingChanged += (_, e) => seen.Add(e.Reading.RelativeAltitude);

        // Act
        await altimeter.StartAsync();
        foreach (var pressure in new[] { "1013.25", "1013.25", "1012.89", "1012.89" })
        {
            Say($$$"""{"readings": {"Altimeter": [{{{pressure}}}]}}""");
            _clock.Advance(TimeSpan.FromSeconds(1));
        }

        // Assert
        seen.Count.ShouldBe(2);
        seen[0].ShouldBe(0);
        seen[1].ShouldBe(3, 0.05);
    }

    [Fact]
    public async Task Permission_IsAskedOnTheWatch()
    {
        // Arrange
        var permissions = Create(PreviewPlatform.WearOS, isVirtual: false, Fine, Coarse).GetRequiredService<IPermissions>();

        // Act
        var before = await permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
        _statuses[Coarse] = "Granted";
        _statuses[Fine] = "Denied";
        var after = await permissions.RequestAsync<Permissions.LocationWhenInUse>();

        // Assert
        before.ShouldBe(PermissionStatus.Unknown);
        after.ShouldBe(PermissionStatus.Limited);
        permissions.ShouldShowRationale<Permissions.LocationWhenInUse>().ShouldBeFalse();
    }

    [Fact]
    public async Task Permission_ThatWasRefused_SaysWhetherItIsAskedAgain()
    {
        // Arrange
        var permissions = Create(PreviewPlatform.WearOS, isVirtual: false, Activity).GetRequiredService<IPermissions>();
        _statuses[Activity] = "Denied";

        // Act
        var status = await permissions.RequestAsync<Permissions.Motion>();

        // Assert
        status.ShouldBe(PermissionStatus.Denied);
        permissions.ShouldShowRationale<Permissions.Motion>().ShouldBeTrue();
    }

    [Fact]
    public async Task LocationAlways_IsASecondQuestion()
    {
        // Arrange
        var permissions = Create(PreviewPlatform.WearOS, isVirtual: false, Fine, Coarse, Background).GetRequiredService<IPermissions>();
        _answerQuestions = true;

        // Act
        var status = await permissions.RequestAsync<Permissions.LocationAlways>();

        // Assert
        status.ShouldBe(PermissionStatus.Granted);
        _calls.Where(call => call.GetProperty("call").GetString() == "permissions.request")
            .Select(call => call.GetProperty("arguments").GetRawText())
            .ShouldBe([$$"""{"names":["{{Fine}}","{{Coarse}}"]}""", $$"""{"names":["{{Background}}"]}"""]);
    }

    [Theory]
    [InlineData(0, PermissionStatus.Unknown)]
    [InlineData(2, PermissionStatus.Denied)]
    [InlineData(4, PermissionStatus.Granted)]
    [InlineData(0x204, PermissionStatus.Limited)]
    public async Task Permission_OnAnAppleWatch_ReadsApplesNumbers(int number, PermissionStatus expected)
    {
        // Arrange
        var permissions = Create(PreviewPlatform.watchOS, isVirtual: false, "Permissions.LocationWhenInUse").GetRequiredService<IPermissions>();
        _applesAnswer = number;

        // Act
        var status = await permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();

        // Assert
        status.ShouldBe(expected);
        Texts().ShouldBe(["""{"call":"permissions.check","id":1,"arguments":{"permission":"Permissions.LocationWhenInUse"}}"""]);
    }

    [Fact]
    public async Task Permission_ThatTheWatchCantAskFor_IsAnsweredByThePage()
    {
        // Arrange
        var permissions = Create(PreviewPlatform.WearOS, isVirtual: false, Activity).GetRequiredService<IPermissions>();

        // Act
        var status = await permissions.RequestAsync<Permissions.Microphone>();

        // Assert
        status.ShouldBe(PermissionStatus.Granted);
        _calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetLocation_IsTheWatchs()
    {
        // Arrange
        var geolocation = CreateGeolocation("Gps");
        _location = """{"latitude": 48.5, "longitude": 17.25, "accuracy": 4, "speed": 1.5, "timestamp": "2026-12-26T09:00:00.500Z"}""";

        // Act
        var location = await geolocation.GetLocationAsync(
            new GeolocationRequest { DesiredAccuracy = GeolocationAccuracy.High }, TestContext.Current.CancellationToken);
        var last = await geolocation.GetLastKnownLocationAsync();

        // Assert
        var expected = new Location(48.5, 17.25, new DateTimeOffset(2026, 12, 26, 9, 0, 0, 500, TimeSpan.Zero)) { Accuracy = 4, Speed = 1.5 };
        location.ShouldBe(expected);
        last.ShouldBe(expected);
        geolocation.HasGps.ShouldBeTrue();
        _calls.Single(call => call.GetProperty("call").GetString() == "location.get").GetProperty("arguments").GetRawText().ShouldBe("""{"accuracy":"High"}""");
    }

    [Fact]
    public async Task GetLocation_IsNullAndCancelled_WhenTheWatchFindsNoneInTime()
    {
        // Arrange
        var geolocation = CreateGeolocation();

        // Act
        var location = await geolocation.GetLocationAsync(
            new GeolocationRequest { Timeout = TimeSpan.FromMilliseconds(50) }, TestContext.Current.CancellationToken);

        // Assert
        location.ShouldBeNull();
        geolocation.HasGps.ShouldBeFalse();
        var question = _calls.Single(call => call.GetProperty("call").GetString() == "location.get").GetProperty("id").GetInt64();
        _calls[^1].GetRawText().ShouldBe($$$"""{"call":"location.cancel","arguments":{"id":{{{question}}}}}""");
    }

    [Fact]
    public async Task GetLocation_ThatTheAppCancels_Throws()
    {
        // Arrange
        var geolocation = CreateGeolocation();
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        // Act
        var get = () => geolocation.GetLocationAsync(cancellationToken: cancellation.Token);

        // Assert
        await get.ShouldThrowAsync<OperationCanceledException>();
        Names()[^1].ShouldBe("location.cancel");
    }

    [Fact]
    public async Task Location_WithoutPermission_Throws()
    {
        // Arrange
        var geolocation = CreateGeolocation();
        _statuses[Fine] = "Denied";
        _statuses[Coarse] = "Denied";

        // Act
        var get = () => geolocation.GetLocationAsync(cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        await get.ShouldThrowAsync<PermissionException>();
        Names().ShouldNotContain("location.get");
    }

    [Fact]
    public async Task Listening_GivesTheWatchsPositions_AndSaysWhenNoneCome()
    {
        // Arrange
        var geolocation = CreateGeolocation();
        var seen = new List<string>();
        geolocation.LocationChanged += (_, e) => seen.Add(FormattableString.Invariant($"{e.Location.Latitude}"));
        geolocation.ListeningFailed += (_, e) => seen.Add(e.Error.ToString());

        // Act
        var isStarted = await geolocation.StartListeningForegroundAsync(
            new GeolocationListeningRequest { MinimumTime = TimeSpan.FromSeconds(5), MaximumDelay = TimeSpan.FromSeconds(10) });
        Say("""{"locationFailed": "Unauthorized"}""");
        _clock.Advance(TimeSpan.FromSeconds(71));
        Say("""{"location": {"latitude": 1, "longitude": 2, "timestamp": "2026-12-26T09:00:00Z"}}""");
        _clock.Advance(TimeSpan.FromSeconds(60));
        seen.Add("a minute later");
        _clock.Advance(TimeSpan.FromSeconds(11));
        geolocation.StopListeningForeground();
        Say("""{"location": {"latitude": 3, "longitude": 4, "timestamp": "2026-12-26T09:00:00Z"}}""");

        // Assert
        isStarted.ShouldBeTrue();
        seen.ShouldBe(["Unauthorized", "1", "a minute later", "PositionUnavailable"]);
        Names()[^2..].ShouldBe(["location.start", "location.stop"]);
        _calls[^2].GetProperty("arguments").GetRawText().ShouldBe("""{"accuracy":"Default","minimumTime":5000,"maximumDelay":10000}""");
    }

    [Fact]
    public async Task Listening_OnAnAppleWatch_KeepsTheMinimumTime()
    {
        // Arrange
        var geolocation = Create(PreviewPlatform.watchOS, isVirtual: false, "Location", "Gps", "Permissions.LocationWhenInUse").GetRequiredService<IGeolocation>();
        _applesAnswer = 4;
        var latitudes = new List<double>();
        geolocation.LocationChanged += (_, e) => latitudes.Add(e.Location.Latitude);

        // Act
        await geolocation.StartListeningForegroundAsync(new GeolocationListeningRequest { MinimumTime = TimeSpan.FromSeconds(5) });
        Say("""{"location": {"latitude": 1, "longitude": 2, "timestamp": "2026-12-26T09:00:00Z"}}""");
        Say("""{"location": {"latitude": 2, "longitude": 2, "timestamp": "2026-12-26T09:00:04.9Z"}}""");
        Say("""{"location": {"latitude": 3, "longitude": 2, "timestamp": "2026-12-26T09:00:05Z"}}""");

        // Assert
        latitudes.ShouldBe([1, 3]);
    }

    [Theory]
    [InlineData("\"result\": false", GeolocationError.PositionUnavailable)]
    [InlineData("\"error\": \"No permission\"", GeolocationError.Unauthorized)]
    public async Task Listening_ThatGoesOnWithTheWatch_SaysWhenItCant(string answer, GeolocationError expected)
    {
        // Arrange
        var provider = Create(PreviewPlatform.WearOS, isVirtual: false, "Location", Fine, Coarse);
        var watch = provider.GetRequiredService<PreviewWatch>();
        var geolocation = provider.GetRequiredService<IGeolocation>();
        var failed = new TaskCompletionSource<GeolocationError>();
        geolocation.ListeningFailed += (_, e) => failed.TrySetResult(e.Error);
        _listeningAnswer = answer;
        watch.Settings = watch.Settings with { IsSimulated = true };
        await geolocation.StartListeningForegroundAsync(new GeolocationListeningRequest());

        // Act
        watch.Settings = watch.Settings with { IsSimulated = false };

        // Assert
        (await failed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)).ShouldBe(expected);
        geolocation.IsListeningForeground.ShouldBeTrue();
    }

    [Theory]
    [InlineData("\"result\": false", false)]
    [InlineData("\"error\": \"Only with the precise location\"", true)]
    public async Task Listening_ThatTheWatchCantStart_IsOver(string answer, bool isRefused)
    {
        // Arrange
        var geolocation = CreateGeolocation();
        _listeningAnswer = answer;

        // Act
        var start = () => geolocation.StartListeningForegroundAsync(new GeolocationListeningRequest());

        // Assert
        if (isRefused)
        {
            (await start.ShouldThrowAsync<PermissionException>()).Message.ShouldBe("Only with the precise location");
        }
        else
        {
            (await start()).ShouldBeFalse();
        }

        geolocation.IsListeningForeground.ShouldBeFalse();
        Names()[^1].ShouldBe("location.stop");
    }

    [Fact]
    public void ShowSettings_OpensThemOnTheWatch()
    {
        // Arrange
        var appInfo = Create(PreviewPlatform.WearOS, isVirtual: false).GetRequiredService<IAppInfo>();

        // Act
        appInfo.ShowSettingsUI();

        // Assert
        Names().ShouldBe(["app.showSettings"]);
    }

    private IGeolocation CreateGeolocation(params string[] features)
    {
        _statuses[Fine] = "Granted";
        _statuses[Coarse] = "Granted";
        return Create(PreviewPlatform.WearOS, isVirtual: false, ["Location", Fine, Coarse, .. features]).GetRequiredService<IGeolocation>();
    }

    private ServiceProvider Create(PreviewPlatform platform, bool isVirtual, params string[] features)
    {
        _live = new LiveWatch(features);
        _live.Called += OnCalled;
        var watch = new PreviewWatch(platform) { Live = _live, Device = new PreviewDevice { IsVirtual = isVirtual } };
        var services = new ServiceCollection();
        services.AddSingleton(TestWatchEvents.Unguarded);
        services.AddSingleton<TimeProvider>(_clock);
        services.AddSingleton(watch);
        PreviewEssentials.AddTo(services, watch);
        services.AddLogging(logging => logging.ClearProviders());
        var provider = services.BuildServiceProvider();
        _providers.Add(provider);
        return provider;
    }

    private void OnCalled(byte[] json)
    {
        var call = JsonDocument.Parse(json).RootElement;
        _calls.Add(call);
        if (!call.TryGetProperty("id", out var id))
        {
            return;
        }

        var answer = Answer(call.GetProperty("call").GetString()!, call.GetProperty("arguments"));
        if (answer is not null)
        {
            Say($$"""{"answer": {{id}}, {{answer}}}""");
        }
    }

    // Null when the watch doesn't answer.
    private string? Answer(string api, JsonElement arguments)
    {
        switch (api)
        {
            case "location.start":
                return _listeningAnswer;
            case "location.get" or "location.last":
                return _location is null ? null : $"\"result\": {_location}";
            case "permissions.check" or "permissions.request" when arguments.TryGetProperty("permission", out _):
                return $"\"result\": {_applesAnswer}";
        }

        var names = arguments.GetProperty("names").EnumerateArray().Select(name => name.GetString()!).ToList();
        if (api == "permissions.request")
        {
            if (_answerQuestions)
            {
                names.ForEach(name => _statuses[name] = "Granted");
            }

            return "\"result\": null";
        }

        var states = names.ToDictionary(name => name, name => new { status = _statuses.GetValueOrDefault(name, "Unknown"), isAskedAgain = true });
        return $"\"result\": {JsonSerializer.Serialize(new { isLocationOn = true, permissions = states })}";
    }

    private void Say(string json)
    {
        _live!.Receive(JsonDocument.Parse(json).RootElement);
    }

    private string[] Names()
    {
        return [.. _calls.Select(call => call.GetProperty("call").GetString()!)];
    }

    private string[] Texts()
    {
        return [.. _calls.Select(call => call.GetRawText())];
    }
}
