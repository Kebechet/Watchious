using Shouldly;
using Watchious.Controls;
using Watchious.Testing;
using Xunit;

namespace Watchious.EndToEnd.Tests;

public class CounterTests
{
    [Fact]
    public async Task Tap_OnTheCounterButton_Counts()
    {
        // Arrange
        await using var watch = await CounterWatch.StartAsync();

        // Act
        await watch.Find<Button>("+1").TapAsync();

        // Assert
        watch.Find<Label>("Count: 1").IsShown.ShouldBeTrue();
    }

    [Fact]
    public async Task Dialog_IsAnswered()
    {
        // Arrange
        await using var watch = await CounterWatch.StartAsync("/dialogs");

        // Act
        await watch.Find<Button>("Rename").TapAsync();
        await watch.Find<TextField>().EnterTextAsync("Evening run");
        await watch.Find<Button>("Save").TapAsync();

        // Assert
        watch.FindAll<Label>().Select(label => label.Text).ShouldBe(["Evening run", "Renamed"]);
    }

    [Fact]
    public async Task Tabs_AreTurned()
    {
        // Arrange
        await using var watch = await CounterWatch.StartAsync("/tabs");

        // Act
        await watch.Find<TabView>().SwipeAsync(SwipeDirection.Up);
        await watch.Find<TabView>().SelectAsync(2);
        await watch.Find<Button>("New lap").TapAsync();
        await watch.Find<TabView>().SelectAsync(0);

        // Assert
        watch.Find<Label>("9 laps").IsShown.ShouldBeTrue();
    }

    [Fact]
    public async Task Links_OpenPagesToGoBackFrom()
    {
        // Arrange
        await using var watch = await CounterWatch.StartAsync("/goals");
        var goal = watch.FindAll<NavigationLink>()[0];

        // Act
        await goal.TapAsync();
        var route = watch.Route;
        await watch.GoBackAsync();

        // Assert
        route.ShouldStartWith("/goal/");
        watch.Route.ShouldBe("/goals");
        goal.IsShown.ShouldBeTrue();
    }

    [Fact]
    public async Task Error_OfTheApp_FailsTheTest()
    {
        // Arrange
        await using var watch = await CounterWatch.StartAsync("/errors");

        // Act
        var exception = await Should.ThrowAsync<AppErrorException>(() => watch.Find<Button>("Throw").TapAsync());

        // Assert
        exception.Message.ShouldContain("The button threw.");
    }
}
