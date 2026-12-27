using System.Globalization;
using System.Security.Cryptography;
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
        // The app keeps it, so on a watch it can be the one of an earlier run.
        var text = watch.FindAll<Label>().Select(label => label.Text).First(text => text.StartsWith("Count: "));
        var count = int.Parse(text["Count: ".Length..], CultureInfo.InvariantCulture);

        // Act
        await watch.Find<Button>("+1").TapAsync();

        // Assert
        watch.Find<Label>($"Count: {count + 1}").IsShown.ShouldBeTrue();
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
    public async Task Screenshot_ShowsWhatHasChanged()
    {
        // Arrange
        await using var watch = await CounterWatch.StartAsync("/goal/Steps");
        var remote = watch as RemoteWatch;
        Assert.SkipWhen(remote is null, "Only a watch has a screen to take a picture of.");
        var (before, after) = (Path.GetTempFileName(), Path.GetTempFileName());

        // Act
        await remote.TakeScreenshotAsync(before, TestContext.Current.CancellationToken);
        await remote.Find<Button>("Done").TapAsync();
        await remote.TakeScreenshotAsync(after, TestContext.Current.CancellationToken);

        // Assert
        var pictures = new[] { before, after }.Select(File.ReadAllBytes).ToList();
        File.Delete(before);
        File.Delete(after);
        pictures.ShouldAllBe(picture => picture.Length > 1000);
        pictures[1].ShouldNotBe(pictures[0]);
    }

    [Fact]
    public async Task RepeatingAnimation_MovesByItself()
    {
        // Arrange
        await using var watch = await CounterWatch.StartAsync("/animations");
        var remote = watch as RemoteWatch;
        Assert.SkipWhen(remote is null, "Only a watch draws the beats of the page's heart.");
        var pictures = new HashSet<string>();
        var file = Path.GetTempFileName();

        // Act
        for (var picture = 0; picture < 5; picture++)
        {
            await remote.TakeScreenshotAsync(file, TestContext.Current.CancellationToken);
            pictures.Add(Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken))));
        }

        // Assert
        File.Delete(file);
        // The clock on the screen could make two of them different.
        pictures.Count.ShouldBeGreaterThan(2);
    }

    [Fact]
    public async Task Motion_EndsOnTheWatch()
    {
        // Arrange
        await using var watch = await CounterWatch.StartAsync("/animations");

        // Act
        await watch.Find<Button>("Shake").TapAsync();
        await watch.Find<Button>("Lap").TapAsync();

        // Assert
        watch.Find<Label>("72 bpm").IsShown.ShouldBeTrue();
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
