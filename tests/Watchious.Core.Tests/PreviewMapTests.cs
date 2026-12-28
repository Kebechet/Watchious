using System.Globalization;
using Shouldly;
using Watchious.Controls.Maps;
using Watchious.Essentials;
using Xunit;

namespace Watchious.Core.Tests;

// The map of the preview's page (map.js), with the steps of GoldenMapPage.razor. It is 200 pixels wide and high here.
public sealed class PreviewMapTests : IDisposable
{
    private const string Map = "[...nodes.values()].find(node => node.type === 'NativeView').element";
    private const string Pins = $"{Map}.childNodes.filter(node => node.className === 'map-pin')";
    private const string Picture = $"{Map}.childNodes[0].childNodes";

    private PreviewPage? _page;

    private PreviewPage Page => _page!;

    public void Dispose()
    {
        _page?.Dispose();
    }

    [Theory]
    [InlineData("wearos")]
    [InlineData("watchos")]
    public void Map_BecomesTheRecordedTree_WithoutItsName(string platform)
    {
        // Arrange
        using var page = new PreviewPage(platform);

        foreach (var batch in GoldenFile.Parse(GoldenFile.Read(MapTests.GoldenMap)))
        {
            // Act
            var failure = page.Apply(batch.Patches);

            // Assert
            failure.ShouldBeNull();
            page.Tree.Split('\n').ShouldBe(batch.Tree);
            page.Evaluate($"{Map}.className").ShouldContain(" map");
        }

        page.Warnings.ShouldBeEmpty();
    }

    [Fact]
    public void WithoutARegion_AllPinsAreShown_BelowTheTime()
    {
        // Act
        Open(steps: 1);

        // Assert
        var (start, car) = (PinAt("Start"), PinAt("Car"));
        start.Y.ShouldBe(58, 0.1);
        car.Y.ShouldBe(157, 0.1);
        (start.X + car.X).ShouldBe(200, 0.1);
        start.X.ShouldBeInRange(16, 100);
        Page.Evaluate($"{Pins}.find(pin => pin.attributes['aria-label'] === 'Start').style.color").ShouldBe("#008000FF");
        Count("polyline").ShouldBe(1);
        Count("circle").ShouldBe(0);
        Count("line").ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Region_IsShown_WithItsMiddleInTheMiddle()
    {
        // Act
        Open(steps: 2);

        // Assert
        var (start, car) = (PinAt("Start"), PinAt("Car"));
        car.X.ShouldBe(100, 0.1);
        car.Y.ShouldBe(100, 0.1);
        // 356 metres to the north, where the smaller side of the room, 114 pixels, is 300 metres.
        (car.Y - start.Y).ShouldBe(356 * 114 / 300d, 1);
    }

    [Fact]
    public void Following_KeepsTheUserInTheMiddle_AndGoesOnAfterZooming()
    {
        // Arrange
        Open(steps: 3);
        var car = PinAt("Car");

        // Act
        Turn(notches: 2);

        // Assert
        UserAt().ShouldBe((100, 100));
        (PinAt("Car").X - 100).ShouldBe(2 * (car.X - 100), 0.1);
        Sent().ShouldHaveSingleItem().Name.ShouldBe("Native.regionchanged");
    }

    [Fact]
    public void Drag_MovesTheMap_EndsFollowing_AndTellsTheAppWhereItIs()
    {
        // Arrange
        Open(steps: 3);
        var car = PinAt("Car");

        // Act
        Drag(30, -20);

        // Assert
        var after = PinAt("Car");
        (after.X - car.X).ShouldBe(30, 0.001);
        (after.Y - car.Y).ShouldBe(-20, 0.001);
        var sent = Sent();
        sent.Select(message => message.Name).ShouldBe(["Native.followingended", "Native.regionchanged"]);
        var region = MapText.ReadSpan(sent[1].Value!);
        region.Center.Longitude.ShouldBeLessThan(17.109);
        region.Center.Latitude.ShouldBeLessThan(48.138);
        region.Center.CalculateDistance(new Location(48.138, 17.109), DistanceUnits.Kilometers).ShouldBeInRange(0.03, 0.2);
        (region.LongitudeDegrees / region.LatitudeDegrees).ShouldBe(168 / (114 * Math.Cos(double.DegreesToRadians(48.138))), 0.01);
    }

    [Fact]
    public void RegionThatTheAppSendsBack_DoesntMoveTheMap()
    {
        // Arrange
        Open(steps: 1);
        Drag(10, 0);
        Drag(20, 0);
        var car = PinAt("Car");
        var regions = Sent().Where(message => message.Name == "Native.regionchanged").Select(message => message.Value!).ToList();

        // Act
        SetRegion(regions[0]);
        var afterTheFirst = PinAt("Car");
        SetRegion(regions[1]);
        var afterTheSecond = PinAt("Car");
        SetRegion("48138800 17104800 2698 4043");
        var afterAnother = PinAt("Car");

        // Assert
        afterTheFirst.ShouldBe(car);
        afterTheSecond.ShouldBe(car);
        afterAnother.X.ShouldBe(100, 0.1);
    }

    [Fact]
    public void ClickOnAPin_TellsTheApp_AndShowsItsLabel_UntilAClickBesideIt()
    {
        // Arrange
        Open(steps: 1);

        // Act
        Page.Evaluate($"{Map}.onpointerdown({{ clientX: 50, clientY: 50 }}); {Map}.onpointermove({{ clientX: 53, clientY: 50 }}); {Map}.onpointerup(); ''");
        Page.Evaluate($"{Pins}.find(pin => pin.attributes['aria-label'] === 'Car').onclick(); ''");
        var label = Label();
        var sent = Sent();
        Page.Evaluate($"{Map}.onclick({{ target: {Map} }}); ''");

        // Assert
        label.ShouldBe("Car");
        sent.ShouldHaveSingleItem().Name.ShouldBe("Native.clicked");
        Label().ShouldBeEmpty();
    }

    [Theory]
    // Disabled.
    [InlineData(5)]
    // Without scrolling and zooming.
    [InlineData(6)]
    public void MapThatCantBeMoved_StaysWhereItIs(int steps)
    {
        // Arrange
        Open(steps);
        var car = PinAt("Car");

        // Act
        Drag(30, 30);
        Turn(notches: 1);

        // Assert
        PinAt("Car").ShouldBe(car);
        Sent().ShouldBeEmpty();
        Page.Evaluate($"String({Pins}[0].disabled)").ShouldBe(steps == 5 ? "true" : "false");
    }

    [Fact]
    public void DimmedMap_HasNoGrid()
    {
        // Arrange
        Open(steps: 4);

        // Act
        Page.Evaluate("isAmbient = true; redraw(); ''");

        // Assert
        Count("line").ShouldBe(0);
        Count("circle").ShouldBe(1);
        Count("polyline").ShouldBe(1);
    }

    [Fact]
    public void PinThatIsGone_IsTakenAway()
    {
        // Arrange
        Open(steps: 1);
        var before = Labels();

        // Act
        foreach (var batch in GoldenFile.Parse(GoldenFile.Read(MapTests.GoldenMap)).Skip(1).Take(3))
        {
            Page.Apply(batch.Patches).ShouldBeNull();
        }

        // Assert
        before.ShouldBe("Start|Car|");
        Labels().ShouldBe("Start|Car");

        string Labels() => Page.Evaluate($"{Pins}.map(pin => pin.attributes['aria-label']).join('|')");
    }

    private void Open(int steps)
    {
        _page = PreviewPage.OpenGolden("wearos", MapTests.GoldenMap, steps);
        Page.Evaluate("socket.readyState = WebSocket.OPEN; window.testSocket.sent.length = 0; window.setTimeout = (run) => { run(); return 1; }; ''");
        // Whatever the map did before it had a size it does now.
        Page.Evaluate($"{Map}.offsetWidth = 200; {Map}.offsetHeight = 200; redraw(); ''");
    }

    private void Drag(int right, int down)
    {
        Page.Evaluate($"{Map}.onpointerdown({{ clientX: 100, clientY: 100 }}); ''");
        Page.Evaluate($"{Map}.onpointermove({{ clientX: {100 + right / 2}, clientY: {100 + down / 2} }}); ''");
        Page.Evaluate($"{Map}.onpointermove({{ clientX: {100 + right}, clientY: {100 + down} }}); ''");
        Page.Evaluate($"{Map}.onpointerup(); ''");
    }

    private void Turn(int notches)
    {
        Page.Evaluate($"{Map}.onwheel({{ preventDefault() {{}}, deltaMode: WheelEvent.DOM_DELTA_LINE, deltaY: {3 * notches} }}); ''");
    }

    private void SetRegion(string region)
    {
        Page.Evaluate($"[...nodes.values()].find(node => node.type === 'NativeView').attributes.set('Native.Region', '{region}'); redraw(); ''");
    }

    private (double X, double Y) PinAt(string label)
    {
        return Point(Page.Evaluate($"(({{ left, top }}) => `${{parseFloat(left)}} ${{parseFloat(top)}}`)({Pins}.find(pin => pin.attributes['aria-label'] === '{label}').style)"));
    }

    private (double X, double Y) UserAt()
    {
        var (x, y) = Point(Page.Evaluate($"(({{ cx, cy }}) => `${{cx}} ${{cy}}`)({Picture}.find(node => node.tag === 'circle').attributes)"));
        return (Math.Round(x, 3), Math.Round(y, 3));
    }

    private static (double X, double Y) Point(string text)
    {
        var values = text.Split(' ').Select(value => double.Parse(value, CultureInfo.InvariantCulture)).ToArray();
        return (Math.Round(values[0], 6), Math.Round(values[1], 6));
    }

    private int Count(string tag)
    {
        return int.Parse(Page.Evaluate($"String({Picture}.filter(node => node.tag === '{tag}').length)"), CultureInfo.InvariantCulture);
    }

    private string Label()
    {
        return Page.Evaluate($"{Map}.childNodes.find(node => node.className === 'map-label')?.textContent ?? ''");
    }

    private List<(string Name, string? Value)> Sent()
    {
        var text = Page.Evaluate("window.testSocket.sent.filter(message => message.name).map(message => `${message.name}=${message.value ?? ''}`).join('\\n')");
        return [.. text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split('=')).Select(parts => (parts[0], (string?)parts[1]))];
    }
}
