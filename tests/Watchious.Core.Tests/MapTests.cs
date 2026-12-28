using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Controls.Maps;
using Watchious.Core.Tests.Pages;
using Watchious.Essentials;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

// Kebechet.Watchious.Controls.Maps: what C# sends to the watch's map, and hears from it.
public sealed class MapTests
{
    // Read by the Compose map's own tests (platforms/WearOS/maps) and by PreviewMapTests. It isn't in tests/golden, since the hosts' tests
    // there don't have the package's views.
    public const string GoldenMap = "../maps/map";

    private static readonly Location Castle = new(48.142, 17.1);
    private static readonly Location River = new(48.138, 17.109);

    private readonly FakePermissions _permissions = new();
    private readonly FakeSimulatedWatch _simulatedWatch = new() { Location = River };

    [Fact]
    public async Task RecordedMap_IsWhatTheRendererSends()
    {
        // Arrange
        var state = new GoldenState();
        var host = new GoldenHost("A map with pins and a line: all of them, a region, the user, changed ones, disabled, and between other controls.");
        await using var app = CreateApp<GoldenMapPage>(services => services.AddSingleton(state).AddSingleton<ISimulatedWatch>(_simulatedWatch));

        // Act
        await app.StartAsync(host);
        for (state.Step = 1; state.Step < 6; state.Step++)
        {
            await state.RefreshAsync();
        }

        // Assert
        host.Errors.ShouldBeEmpty();
        GoldenFile.Compare(GoldenMap, host.Text).ShouldBeNull();
    }

    [Fact]
    public async Task Map_SendsItsAttributes_WithPositionsInMillionthsOfADegree()
    {
        // Act
        var map = await RenderAsync(builder =>
        {
            builder.OpenComponent<Map>(0);
            builder.AddComponentParameter(1, nameof(Map.Region), new MapSpan(new Location(-48.1435, 17.1077), 0.009, 0.0135));
            builder.AddComponentParameter(2, nameof(Map.MapType), MapType.Satellite);
            builder.AddComponentParameter(3, nameof(Map.IsScrollEnabled), false);
            builder.AddComponentParameter(4, nameof(Map.ChildContent), (RenderFragment)(content =>
            {
                content.OpenComponent<Pin>(0);
                content.AddComponentParameter(1, nameof(Pin.Location), new Location(0.0000004, -0.0000006));
                content.AddComponentParameter(2, nameof(Pin.Label), "Island");
                content.AddComponentParameter(3, nameof(Pin.Color), Colors.Green);
                content.CloseComponent();
                content.OpenComponent<Polyline>(4);
                content.AddComponentParameter(5, nameof(Polyline.Geopath), new[] { Castle, River });
                content.CloseComponent();
            }));
            builder.CloseComponent();
        });

        // Assert
        map.Attribute("ViewName").ShouldBe("Watchious.Map");
        map.Attribute("FillsScreen").ShouldBe("true");
        map.Attribute("Native.Region").ShouldBe("-48143500 17107700 9000 13500");
        map.Attribute("Native.MapType").ShouldBe("Satellite");
        map.Attribute("Native.IsScrollEnabled").ShouldBe("false");
        map.Attribute("Native.IsZoomEnabled").ShouldBe("true");
        map.Attribute("Native.IsShowingUser").ShouldBe("false");
        map.Attributes.Keys.ShouldNotContain("Native.UserLocation");
        map.Events.ShouldBeEmpty();
        map.Children[0].Attribute("PartName").ShouldBe("Pin");
        map.Children[0].Attribute("Native.Location").ShouldBe("0 -1");
        map.Children[0].Attribute("Native.Label").ShouldBe("Island");
        map.Children[0].Attribute("Native.Color").ShouldBe("#008000FF");
        map.Children[0].Events.ShouldBeEmpty();
        map.Children[1].Attribute("PartName").ShouldBe("Polyline");
        map.Children[1].Attribute("Native.StrokeWidth").ShouldBe("4");
        map.Children[1].Attribute("Native.Path0").ShouldBe("48142000 17100000 -4000 9000");
        _permissions.Requests.ShouldBe(0);
    }

    [Fact]
    public void GrowingWalk_SendsOnlyItsLastPieceAgain()
    {
        // Arrange
        var walk = Enumerable.Range(0, 250).Select(step => new Location(48 + step * 0.0001, 17)).ToList();

        // Act
        var before = MapText.PiecesOf(walk).ToList();
        walk.Add(new Location(48.03, 17.001));
        var after = MapText.PiecesOf(walk).ToList();

        // Assert
        before.Count.ShouldBe(3);
        after.Take(2).ShouldBe(before.Take(2));
        after[1].ShouldStartWith("48010000 17000000 100 0 100 0");
        after[2].ShouldBe($"{before[2]} 5100 1000");
        MapText.PiecesOf([]).ShouldBeEmpty();
    }

    [Fact]
    public async Task Pin_ThatIsTapped_TellsTheApp()
    {
        // Arrange
        var clicked = new List<string>();
        await using var watch = await TestWatch.StartAsync(() => CreateApp(MapWith(new()
        {
            [nameof(Map.ChildContent)] = (RenderFragment)(content =>
            {
                AddPin(content, Castle, "Castle", () => clicked.Add("Castle"));
                AddPin(content, River, "River", () => clicked.Add("River"));
            }),
        })));

        // Act
        await watch.Find<Pin>("River").RaiseNativeEventAsync("clicked");

        // Assert
        clicked.ShouldBe(["River"]);
    }

    [Fact]
    public async Task Region_ThatTheUserMovedTo_ReachesTheApp()
    {
        // Arrange
        MapSpan? region = null;
        await using var watch = await TestWatch.StartAsync(() => CreateApp(MapWith(new()
        {
            [nameof(Map.RegionChanged)] = new EventCallback<MapSpan?>(null, (MapSpan? span) => region = span),
        })));

        // Act
        await watch.Find<Map>().RaiseNativeEventAsync("regionchanged", "48143500 -17107700 9000 13500");

        // Assert
        region.ShouldBe(new MapSpan(new Location(48.1435, -17.1077), 0.009, 0.0135));
    }

    [Theory]
    [InlineData(nameof(Map.IsShowingUser), PermissionStatus.Granted)]
    [InlineData(nameof(Map.IsFollowingUser), PermissionStatus.Granted)]
    [InlineData(nameof(Map.IsFollowingUser), PermissionStatus.Limited)]
    public async Task User_IsShown_OnceTheyAllowIt(string parameter, PermissionStatus answer)
    {
        // Arrange
        var asking = _permissions.Hold();
        var host = new RecordingHost();
        await using var app = CreateApp(MapWith(new() { [parameter] = true }));

        // Act
        await app.StartAsync(host);
        var before = host.LastTree.Single("NativeView").Attribute("Native.IsShowingUser");
        asking.SetResult(answer);
        await app.SettleAsync(Task.CompletedTask);

        // Assert
        var map = host.LastTree.Single("NativeView");
        before.ShouldBe("false");
        map.Attribute("Native.IsShowingUser").ShouldBe("true");
        map.Attribute("Native.IsFollowingUser").ShouldBe(parameter == nameof(Map.IsFollowingUser) ? "true" : "false");
        map.Attributes.Keys.ShouldNotContain("Native.UserLocation");
        _permissions.Requests.ShouldBe(1);
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task RefusedLocation_EndsFollowing_AndIsAskedForAgainOnlyWhenTheAppWantsItAgain()
    {
        // Arrange
        _permissions.Answer = PermissionStatus.Denied;
        var isFollowing = true;
        var changes = new List<bool>();
        var state = new GoldenState();
        await using var app = CreateApp<StepPage>(services =>
        {
            services.AddSingleton(state);
            services.AddSingleton<RenderFragment>(builder => MapWith(new()
            {
                [nameof(Map.IsShowingUser)] = true,
                [nameof(Map.IsFollowingUser)] = isFollowing,
                [nameof(Map.IsFollowingUserChanged)] = new EventCallback<bool>(null, (bool value) =>
                {
                    changes.Add(value);
                    isFollowing = value;
                }),
            })(builder));
        });
        var host = new RecordingHost();

        // Act
        await app.StartAsync(host);
        await state.RefreshAsync();
        await state.RefreshAsync();
        var requestsAfterRefusal = _permissions.Requests;
        _permissions.Answer = PermissionStatus.Granted;
        isFollowing = true;
        await state.RefreshAsync();
        await app.SettleAsync(Task.CompletedTask);

        // Assert
        changes.ShouldBe([false]);
        requestsAfterRefusal.ShouldBe(1);
        _permissions.Requests.ShouldBe(2);
        host.LastTree.Single("NativeView").Attribute("Native.IsFollowingUser").ShouldBe("true");
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task UserWhoMovesTheMap_EndsFollowing()
    {
        // Arrange
        var changes = new List<bool>();
        await using var watch = await TestWatch.StartAsync(() => CreateApp(MapWith(new()
        {
            [nameof(Map.IsFollowingUser)] = true,
            [nameof(Map.IsFollowingUserChanged)] = new EventCallback<bool>(null, (bool value) => changes.Add(value)),
        })));

        // Act
        await watch.Find<Map>().RaiseNativeEventAsync("followingended");

        // Assert
        changes.ShouldBe([false]);
    }

    [Fact]
    public async Task SimulatedUser_Moves_UntilTheMapIsGone()
    {
        // Arrange
        var state = new GoldenState();
        RenderFragment? map = MapWith(new() { [nameof(Map.IsShowingUser)] = true });
        var host = new RecordingHost();
        await using var app = CreateApp<StepPage>(services =>
        {
            services.AddSingleton<ISimulatedWatch>(_simulatedWatch);
            services.AddSingleton(state);
            services.AddSingleton<RenderFragment>(builder => map?.Invoke(builder));
        });

        // Act
        await app.StartAsync(host);
        await app.SettleAsync(Task.CompletedTask);
        var first = host.LastTree.Single("NativeView").Attribute("Native.UserLocation");
        _simulatedWatch.Location = Castle;
        _simulatedWatch.Tick();
        await app.SettleAsync(Task.CompletedTask);
        var second = host.LastTree.Single("NativeView").Attribute("Native.UserLocation");
        _simulatedWatch.Location = null;
        _simulatedWatch.Tick();
        await app.SettleAsync(Task.CompletedTask);
        var none = host.LastTree.Single("NativeView").Attributes.ContainsKey("Native.UserLocation");
        var isTickingBefore = _simulatedWatch.IsTicking;
        map = null;
        await state.RefreshAsync();

        // Assert
        first.ShouldBe("48138000 17109000");
        second.ShouldBe("48142000 17100000");
        none.ShouldBeFalse();
        isTickingBefore.ShouldBeTrue();
        _simulatedWatch.IsTicking.ShouldBeFalse();
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task MapThatIsGoneBeforeTheAnswer_StartsNothing()
    {
        // Arrange
        var asking = _permissions.Hold();
        var state = new GoldenState();
        RenderFragment? map = MapWith(new() { [nameof(Map.IsShowingUser)] = true });
        await using var app = CreateApp<StepPage>(services =>
        {
            services.AddSingleton<ISimulatedWatch>(_simulatedWatch);
            services.AddSingleton(state);
            services.AddSingleton<RenderFragment>(builder => map?.Invoke(builder));
        });
        var host = new RecordingHost();
        await app.StartAsync(host);

        // Act
        map = null;
        await state.RefreshAsync();
        asking.SetResult(PermissionStatus.Granted);
        await app.SettleAsync(Task.CompletedTask);

        // Assert
        _permissions.Requests.ShouldBe(1);
        _simulatedWatch.IsTicking.ShouldBeFalse();
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task PinWithoutALocation_SaysSo()
    {
        // Arrange
        var errors = new RecordingErrorHandler();
        await using var app = CreateApp<FragmentPage>(services => services
            .AddSingleton<IWatchiousErrorHandler>(errors)
            .AddSingleton(MapWith(new() { [nameof(Map.ChildContent)] = (RenderFragment)(content => AddPin(content, null, "Car")) })));

        // Act
        await app.StartAsync(new RecordingHost());

        // Assert
        errors.Exceptions.ShouldHaveSingleItem().Message.ShouldBe("The Pin \"Car\" has no Location.");
    }

    [Theory]
    [InlineData(91, 0)]
    [InlineData(0, -180.1)]
    [InlineData(double.NaN, 0)]
    [InlineData(0, double.NaN)]
    public void PositionThatIsNotOnEarth_IsRefused(double latitude, double longitude)
    {
        // Arrange
        var nowhere = new Location(latitude, longitude);

        // Act
        var span = () => new MapSpan(nowhere, 1, 1);
        var text = () => MapText.Of(nowhere);
        var path = () => MapText.PiecesOf([Castle, nowhere]).ToList();

        // Assert
        span.ShouldThrow<ArgumentOutOfRangeException>().ParamName.ShouldBe("center");
        text.ShouldThrow<ArgumentOutOfRangeException>();
        path.ShouldThrow<ArgumentOutOfRangeException>().ParamName.ShouldBe("path");
    }

    [Fact]
    public void Span_AroundAPosition_GoesAsFarInEachDirection()
    {
        // Act
        var span = MapSpan.FromCenterAndRadius(new Location(60, 20), Distance.FromKilometers(1));
        var pole = MapSpan.FromCenterAndRadius(new Location(90, 0), Distance.FromKilometers(1));

        // Assert
        var north = new Location(60 + span.LatitudeDegrees / 2, 20);
        var east = new Location(60, 20 + span.LongitudeDegrees / 2);
        north.CalculateDistance(span.Center, DistanceUnits.Kilometers).ShouldBe(1, 0.001);
        east.CalculateDistance(span.Center, DistanceUnits.Kilometers).ShouldBe(1, 0.001);
        span.Radius.Kilometers.ShouldBe(1, 0.001);
        pole.LongitudeDegrees.ShouldBe(360);
    }

    [Fact]
    public void Span_OfPositions_HasAllOfThemInIt()
    {
        // Act
        var walk = MapSpan.FromLocations([Castle, River, new Location(48.14, 17.105)]);
        var single = MapSpan.FromLocations([Castle]);
        var none = () => MapSpan.FromLocations([]);

        // Assert
        walk.Center.Latitude.ShouldBe(48.14, 1e-9);
        walk.Center.Longitude.ShouldBe(17.1045, 1e-9);
        walk.LatitudeDegrees.ShouldBe(0.0044, 1e-9);
        walk.LongitudeDegrees.ShouldBe(0.0099, 1e-9);
        single.Center.ShouldBe(Castle);
        single.Radius.Kilometers.ShouldBe(1, 0.001);
        none.ShouldThrow<ArgumentException>();
    }

    [Theory]
    [InlineData(178, -176, -179)]
    [InlineData(176, -178, 179)]
    public void Span_OverThe180thMeridian_GoesTheShorterWay(double west, double east, double middle)
    {
        // Act
        var span = MapSpan.FromLocations([new Location(10, west), new Location(-10, east)]);

        // Assert
        span.Center.Longitude.ShouldBe(middle, 1e-9);
        span.LongitudeDegrees.ShouldBe(6.6, 1e-9);
    }

    [Fact]
    public void Span_IsZoomedAroundItsMiddle_AndStaysOnEarth()
    {
        // Arrange
        var span = new MapSpan(Castle, 0.01, 0.02);

        // Act
        var closer = span.WithZoom(2);
        var farthest = span.WithZoom(0.00001);
        var closest = new MapSpan(Castle, 0, -1);
        var wrong = () => span.WithZoom(0);

        // Assert
        closer.ShouldBe(new MapSpan(new Location(Castle.Latitude, Castle.Longitude), 0.005, 0.01));
        closer.ShouldNotBe(span);
        closer.GetHashCode().ShouldBe(new MapSpan(Castle, 0.005, 0.01).GetHashCode());
        (farthest.LatitudeDegrees, farthest.LongitudeDegrees).ShouldBe((180, 360));
        closest.LatitudeDegrees.ShouldBeInRange(0.000001, 0.00002);
        closest.LongitudeDegrees.ShouldBe(closest.LatitudeDegrees);
        wrong.ShouldThrow<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Distance_IsInEachUnit()
    {
        // Act
        Action negative = () => Distance.FromMeters(-1);
        Action endless = () => _ = new Distance(double.PositiveInfinity);

        // Assert
        Distance.FromMiles(1).Meters.ShouldBe(1609.344);
        Distance.FromKilometers(1.5).Meters.ShouldBe(1500);
        Distance.FromMeters(1500).Kilometers.ShouldBe(1.5);
        Distance.FromMeters(1609.344).Miles.ShouldBe(1);
        Distance.FromMeters(5).ShouldBe(new Distance(5));
        negative.ShouldThrow<ArgumentOutOfRangeException>();
        endless.ShouldThrow<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void LocationOfTwoDegrees_IsOfNow_AndGoesThroughJson()
    {
        // Act
        var location = new Location(48.1, 17.1);
        var complete = location with { Accuracy = 5, Altitude = 200, Speed = 1.5, Course = 90 };
        var read = JsonSerializer.Deserialize<Location>(JsonSerializer.Serialize(complete));

        // Assert
        (location.Latitude, location.Longitude).ShouldBe((48.1, 17.1));
        location.Timestamp.ShouldBeInRange(DateTimeOffset.UtcNow - TimeSpan.FromMinutes(1), DateTimeOffset.UtcNow);
        read.ShouldBe(complete);
    }

    private static RenderFragment MapWith(Dictionary<string, object?> parameters)
    {
        return builder =>
        {
            builder.OpenComponent<Map>(0);
            builder.AddMultipleAttributes(1, parameters!);
            builder.CloseComponent();
        };
    }

    private static void AddPin(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder, Location? location, string label, Action? onClicked = null)
    {
        builder.OpenComponent<Pin>(0);
        builder.SetKey(label);
        builder.AddComponentParameter(1, nameof(Pin.Location), location);
        builder.AddComponentParameter(2, nameof(Pin.Label), label);
        if (onClicked is not null)
        {
            builder.AddComponentParameter(3, nameof(Pin.MarkerClicked), new EventCallback(null, onClicked));
        }

        builder.CloseComponent();
    }

    private WatchiousApp CreateApp(RenderFragment content)
    {
        return CreateApp<FragmentPage>(services => services.AddSingleton(content));
    }

    private WatchiousApp CreateApp<TPage>(Action<IServiceCollection> configure)
        where TPage : IComponent
    {
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<TPage>();
        builder.Services.AddSingleton<IPermissions>(_permissions);
        configure(builder.Services);
        return builder.Build();
    }

    private async Task<UiNode> RenderAsync(RenderFragment content)
    {
        await using var app = CreateApp(content);
        var host = new RecordingHost();
        await app.StartAsync(host);
        host.Errors.ShouldBeEmpty();
        return host.LastTree.Single("NativeView");
    }

    // Shows a fragment again when the test asks.
    private sealed class StepPage : GoldenPage
    {
        [Inject]
        private RenderFragment Content { get; set; } = null!;

        protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            Content(builder);
        }
    }

    private sealed class FakePermissions : IPermissions
    {
        private TaskCompletionSource<PermissionStatus>? _held;

        public PermissionStatus Answer { get; set; } = PermissionStatus.Granted;

        public int Requests { get; private set; }

        public TaskCompletionSource<PermissionStatus> Hold()
        {
            _held = new TaskCompletionSource<PermissionStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
            return _held;
        }

        public Task<PermissionStatus> CheckStatusAsync<TPermission>()
            where TPermission : Permissions.BasePermission, new()
        {
            throw new NotSupportedException();
        }

        public Task<PermissionStatus> RequestAsync<TPermission>()
            where TPermission : Permissions.BasePermission, new()
        {
            typeof(TPermission).ShouldBe(typeof(Permissions.LocationWhenInUse));
            Requests++;
            return _held?.Task ?? Task.FromResult(Answer);
        }

        public bool ShouldShowRationale<TPermission>()
            where TPermission : Permissions.BasePermission, new()
        {
            return false;
        }
    }

    private sealed class FakeSimulatedWatch : ISimulatedWatch
    {
        private readonly List<Action> _ticks = [];

        public Location? Location { get; set; }

        public bool IsTicking => _ticks.Count > 0;

        public bool IsAppleWatch => false;

        public TimeProvider Clock => TimeProvider.System;

        public void Tick()
        {
            _ticks.ToList().ForEach(tick => tick());
        }

        public SimulatedUser ReadUser()
        {
            return new SimulatedUser(60, 0, 0, 0, Location);
        }

        public IDisposable Every(TimeSpan interval, Action tick)
        {
            _ticks.Add(tick);
            return new Subscription(() => _ticks.Remove(tick));
        }

        public bool? IsAllowed(string permission)
        {
            return null;
        }

        public bool Ask(string permission)
        {
            return false;
        }

        private sealed class Subscription(Action end) : IDisposable
        {
            public void Dispose()
            {
                end();
            }
        }
    }
}
