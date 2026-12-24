using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Essentials;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

// https://github.com/Kebechet/Watchious/issues/111
public class DisplayTests
{
    [Theory]
    [InlineData(384, 384, 2, ScreenSize.Small)]
    [InlineData(454, 454, 2, ScreenSize.Large)]
    [InlineData(450, 450, 2, ScreenSize.Large)]
    [InlineData(449, 449, 2, ScreenSize.Small)]
    // Apple Watch of 40, 42, 44, 45 and 49 mm.
    [InlineData(324, 394, 2, ScreenSize.Small)]
    [InlineData(374, 446, 2, ScreenSize.Small)]
    [InlineData(368, 448, 2, ScreenSize.Small)]
    [InlineData(396, 484, 2, ScreenSize.Large)]
    [InlineData(422, 514, 2, ScreenSize.Large)]
    public void ScreenSize_TellsSmallFromLargeWatches(double width, double height, double density, ScreenSize expected)
    {
        // Arrange
        var display = new DisplayInfo(width, height, density);

        // Act
        var screenSize = display.ScreenSize;

        // Assert
        screenSize.ShouldBe(expected);
    }

    [Theory]
    [InlineData("?width=384&height=384&density=2&isRound=true", 384, 384, 2, true)]
    [InlineData("?width=432&height=432&density=2.125&isRound=true", 432, 432, 2.125, true)]
    [InlineData("?width=360&height=360&density=2&isRound=false", 360, 360, 2, false)]
    // An older live host sends nothing.
    [InlineData("?platform=wearos", 454, 454, 2, true)]
    [InlineData("?width=384&height=0&density=2&isRound=true", 454, 454, 2, true)]
    [InlineData("?width=NaN&height=384&density=2&isRound=true", 454, 454, 2, true)]
    public void PreviewScreen_ComesFromTheAddress(string query, double width, double height, double density, bool isRound)
    {
        // Arrange
        var parsedQuery = new QueryCollection(Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(query));

        // Act
        var screen = PreviewScreen.Parse(parsedQuery, PreviewPlatform.WearOS);

        // Assert
        screen.ShouldBe(new PreviewScreen(new DisplayInfo(width, height, density), isRound));
    }

    [Fact]
    public void AnotherWatch_ChangesTheDisplayUntilItIsDisposed()
    {
        // Arrange
        var watch = new PreviewWatch(PreviewPlatform.WearOS);
        var small = new PreviewScreen(new DisplayInfo(384, 384, 2), IsRound: true);
        var services = new ServiceCollection();
        PreviewEssentials.AddTo(services, watch);
        services.AddSingleton(TestWatchEvents.Unguarded);
        var provider = services.BuildServiceProvider();
        var display = provider.GetRequiredService<IDeviceDisplay>();
        var changes = new List<DisplayInfo>();
        display.MainDisplayInfoChanged += (_, args) => changes.Add(args.DisplayInfo);

        // Act
        watch.Screen = small;
        watch.Screen = small;
        provider.Dispose();
        watch.Screen = PreviewScreen.Default(PreviewPlatform.WearOS);

        // Assert
        changes.ShouldBe([small.Display]);
    }
}
