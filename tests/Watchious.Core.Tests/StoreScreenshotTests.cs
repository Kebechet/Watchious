using Shouldly;
using Watchious.Screenshots;
using Xunit;

namespace Watchious.Core.Tests;

// The tool of dotnet build -t:WatchiousScreenshots.
public class StoreScreenshotTests
{
    private const string Simulators = """
        {
          "devices": {
            "com.apple.CoreSimulator.SimRuntime.iOS-27-2": [
              { "udid": "PHONE", "name": "iPhone Air (49mm)" }
            ],
            "com.apple.CoreSimulator.SimRuntime.watchOS-26-5": [
              { "udid": "OLD-49", "name": "Apple Watch Ultra 3 (49mm)" }
            ],
            "com.apple.CoreSimulator.SimRuntime.watchOS-27-0": [
              { "udid": "SE-44", "name": "Apple Watch SE 3 (44mm)" },
              { "udid": "SERIES-46-0", "name": "Apple Watch Series 12 (46mm)" }
            ],
            "com.apple.CoreSimulator.SimRuntime.watchOS-27-2": [
              { "udid": "SE-40", "name": "Apple Watch SE 3 (40mm)" },
              { "udid": "SERIES-46-2", "name": "Apple Watch Series 12 (46mm)" },
              { "udid": "MADE", "name": "My watch (watchOS 27.2)" }
            ]
          }
        }
        """;

    [Theory]
    [InlineData("/", "start")]
    [InlineData("/workout", "workout")]
    [InlineData("/goal/Steps", "goal-Steps")]
    [InlineData("/trip/New York?day=2", "trip-New-York-day-2")]
    public void NameOf_ARoute_IsAFileName(string route, string name)
    {
        ScreenshotPage.NameOf(route).ShouldBe(name);
    }

    [Fact]
    public async Task Read_TheProjectsSettings_NamesItsPagesAndLanguages()
    {
        // Arrange
        var path = Path.Combine(Path.GetTempPath(), $"watchious-{Guid.NewGuid():N}.settings");
        await File.WriteAllLinesAsync(
            path,
            [
                "project=/src/MyApp.csproj", "platform=watchos", "app=com.example.watchkitapp", "app-bundle=/src/bin/My App.app",
                "minimum-watchos=27.0", "watch=", "android-sdk=", "output=/src/bin/Screenshots/watchos", "help-link=https://example.com/#",
                "language=en", "language=sk", "page=|/workout", "page=goal|/goal/Steps",
            ],
            TestContext.Current.CancellationToken);

        // Act
        var settings = ScreenshotSettings.Read(path);
        File.Delete(path);

        // Assert
        settings.IsWearOS.ShouldBeFalse();
        settings.AppBundle.ShouldBe("/src/bin/My App.app");
        settings.MinimumWatchOSVersion.ShouldBe(new Version(27, 0));
        settings.Watch.ShouldBeNull();
        settings.Languages.ShouldBe(["en", "sk"]);
        settings.Pages.ShouldBe([new ScreenshotPage("workout", "/workout"), new ScreenshotPage("goal", "/goal/Steps")]);
    }

    [Theory]
    [InlineData(454, 454)]
    [InlineData(384, 384)]
    public void FindProblem_WithASizeForGooglePlay_IsNull(int width, int height)
    {
        StoreRules.FindProblem(isWearOS: true, width, height).ShouldBeNull();
    }

    [Theory]
    [InlineData(402, 476)]
    [InlineData(360, 360)]
    public void FindProblem_WithAnotherSizeOnWearOS_SaysWhatGooglePlayTakes(int width, int height)
    {
        StoreRules.FindProblem(isWearOS: true, width, height).ShouldNotBeNull().ShouldContain($"and these are {width}x{height}");
    }

    [Theory]
    [InlineData(422, 514)]
    [InlineData(416, 496)]
    [InlineData(368, 448)]
    public void FindProblem_WithASizeForTheAppStore_IsNull(int width, int height)
    {
        StoreRules.FindProblem(isWearOS: false, width, height).ShouldBeNull();
    }

    [Fact]
    public void FindProblem_WithA42mmWatch_NamesOnesThatWork()
    {
        StoreRules.FindProblem(isWearOS: false, 374, 446).ShouldNotBeNull().ShouldStartWith("App Store Connect takes no pictures of 374x446.");
    }

    [Fact]
    public void Choose_WithoutAWatch_TakesTheLargestThatCanRunTheApp()
    {
        // Act
        var simulator = WatchSimulator.Choose(Simulators, watch: null, new Version(27, 0));

        // Assert
        simulator.ShouldBe(new WatchSimulator("SERIES-46-2", "Apple Watch Series 12 (46mm)", new Version(27, 2)));
    }

    [Theory]
    [InlineData("se-40", "SE-40")]
    [InlineData("Apple Watch SE 3 (44mm)", "SE-44")]
    [InlineData("Apple Watch Series 12 (46mm)", "SERIES-46-2")]
    [InlineData("My watch", "MADE")]
    public void Choose_WithAWatch_FindsItByItsIdOrName(string watch, string id)
    {
        WatchSimulator.Choose(Simulators, watch, new Version(27, 0)).Id.ShouldBe(id);
    }

    [Fact]
    public void Choose_WithoutASuitableWatch_SaysWhichIsMissing()
    {
        // Act
        var exception = Should.Throw<InvalidOperationException>(() => WatchSimulator.Choose(Simulators, watch: null, new Version(28, 0)));

        // Assert
        exception.Message.ShouldStartWith("the Mac has no 44, 46 or 49 mm watch simulator with watchOS 28.0 or later");
    }
}
