using System.Xml.Linq;
using Shouldly;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

// The page that puts the sample's watch face on the watch, and the face itself.
public sealed class SampleWatchFaceTests
{
    private const string Route = "/watch-face";

    [Fact]
    public async Task UsersYes_PutsTheFaceOnTheWatch()
    {
        // Arrange
        await using var watch = await StartAsync(WatchPlatform.WearOS);

        // Act
        await watch.Find<Button>("Use this face").TapAsync();

        // Assert
        await watch.WaitForAsync("The app's face is on your watch.", cancellationToken: TestContext.Current.CancellationToken);
        watch.FindAll<Button>().ShouldBeEmpty();
    }

    [Fact]
    public async Task UsersNo_LeavesTheWayOfTheWatchItself()
    {
        // Arrange
        await using var watch = await StartAsync(WatchPlatform.WearOS);
        watch.Device.PermissionAnswer = PermissionStatus.Denied;

        // Act
        await watch.Find<Button>("Use this face").TapAsync();

        // Assert
        await watch.WaitForAsync("Press long on the watch face and pick \"Counter\".", cancellationToken: TestContext.Current.CancellationToken);
        watch.FindAll<Button>().ShouldBeEmpty();
    }

    [Fact]
    public async Task AppleWatch_TakesNoFaces()
    {
        // Act
        await using var watch = await StartAsync(WatchPlatform.watchOS);

        // Assert
        await watch.WaitForAsync("This watch takes no faces from apps. Wear OS does from version 6 on.", cancellationToken: TestContext.Current.CancellationToken);
        watch.FindAll<Button>().ShouldBeEmpty();
    }

    // The watch's editor shows them in the watch's language.
    [Fact]
    public void Texts_AreThereInEachOfTheAppsLanguages()
    {
        // Arrange
        var folder = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "samples", "Watchious.Samples.Counter.App", "Platforms", "WearOS", "WatchFace");
        var used = XDocument.Load(Path.Combine(folder, "raw", "watchface.xml")).Descendants("ComplicationSlot").Select(slot => slot.Attribute("displayName")!.Value).Order().ToList();

        foreach (var values in new[] { "values", "values-b+sk", "values-b+ar" })
        {
            // Act
            var names = XDocument.Load(Path.Combine(folder, values, "strings.xml")).Descendants("string").Select(text => text.Attribute("name")!.Value).Order().ToList();

            // Assert
            names.ShouldBe(used, values);
        }
    }

    private static Task<TestWatch> StartAsync(WatchPlatform platform)
    {
        return TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Platform = platform, Route = Route });
    }
}
