using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Preview;
using Watchious.Samples.Counter;
using Xunit;

namespace Watchious.Core.Tests;

// The extra buttons of Wear OS watches: https://github.com/Kebechet/Watchious/issues/146
public class HardwareButtonsTests
{
    [Fact]
    public async Task Press_ThatThePageUses_AddsALap()
    {
        // Arrange
        await using var watch = await StartOnLapsAsync();

        // Act
        var isFirstHandled = await watch.PressHardwareButtonAsync(HardwareButton.Stem1);
        var isSecondHandled = await watch.PressHardwareButtonAsync(HardwareButton.Stem2);

        // Assert
        (isFirstHandled, isSecondHandled).ShouldBe((true, true));
        watch.Find<LabeledContent>("Laps").Value.ShouldBe(2);
        watch.Haptics.ShouldBe([HapticFeedback.Click, HapticFeedback.Click]);
    }

    [Fact]
    public async Task Press_ThatThePageDoesntUse_IsLeftToTheWatch()
    {
        // Arrange
        await using var watch = await StartOnLapsAsync();
        await watch.Find<Toggle>("They add a lap").TapAsync();

        // Act
        var isHandled = await watch.PressHardwareButtonAsync(HardwareButton.Stem1);

        // Assert
        isHandled.ShouldBeFalse();
        watch.Find<LabeledContent>("Laps").Value.ShouldBe(0);
    }

    [Fact]
    public async Task Press_AfterThePageIsClosedOrWhileTheAppIsAway_DoesNothing()
    {
        // Arrange
        await using var watch = await StartOnLapsAsync();

        // Act
        watch.Device.AppState = AppState.Background;
        var isHandledInBackground = await watch.PressHardwareButtonAsync(HardwareButton.Stem1);
        watch.Device.AppState = AppState.Active;
        var laps = watch.Find<LabeledContent>("Laps").Value;
        await watch.GoBackAsync();
        var isHandledAfterwards = await watch.PressHardwareButtonAsync(HardwareButton.Stem1);

        // Assert
        (isHandledInBackground, isHandledAfterwards).ShouldBe((false, false));
        laps.ShouldBe(0);
    }

    [Fact]
    public async Task WatchWithoutTheButton_ThrowsInATest()
    {
        // Arrange
        await using var watch = await StartOnLapsAsync();
        watch.Device.HardwareButtonCount = 1;

        // Act
        var press = () => watch.PressHardwareButtonAsync(HardwareButton.Stem2);

        // Assert
        var exception = await press.ShouldThrowAsync<InvalidOperationException>();
        exception.Message.ShouldContain("Stem2");
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(1, "Stem1 Top right 211,56")]
    [InlineData(3, "Stem1 Top right 211,56|Stem2 Bottom right 211,170|Stem3 Center left 0,113")]
    public void SimulatedButtons_AreOnTheRoundWatchsEdge(int count, string expected)
    {
        // Arrange
        var watch = new PreviewWatch(PreviewPlatform.WearOS);
        using var provider = CreatePreview(watch);
        watch.Settings = watch.Settings with { HardwareButtonCount = count };

        // Act
        var buttons = provider.GetRequiredService<IHardwareButtons>();

        // Assert
        buttons.IsSupported.ShouldBe(count > 0);
        string.Join('|', buttons.Buttons.Select(Describe)).ShouldBe(expected);
    }

    [Fact]
    public void SimulatedButtons_OfASquareWatch_AreAtItsSides()
    {
        // Arrange
        var screen = PreviewScreen.Create(360, 360, 2, isRound: false);
        var watch = new PreviewWatch(PreviewPlatform.WearOS) { Screen = screen!.Value };
        using var provider = CreatePreview(watch);

        // Act
        var buttons = provider.GetRequiredService<IHardwareButtons>().Buttons;

        // Assert
        buttons.Select(Describe).ShouldBe(["Stem1 Top, right side 180,45", "Stem2 Bottom, right side 180,135"]);
    }

    [Fact]
    public void AppleWatch_HasNone()
    {
        // Arrange
        using var provider = CreatePreview(new PreviewWatch(PreviewPlatform.watchOS));

        // Act
        var buttons = provider.GetRequiredService<IHardwareButtons>();

        // Assert
        buttons.IsSupported.ShouldBeFalse();
        buttons.Buttons.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("""{"button":"Stem3"}""", HardwareButton.Stem3)]
    [InlineData("""{"button":"Stem4"}""", null)]
    [InlineData("""{"button":"7"}""", null)]
    [InlineData("""{"button":null}""", null)]
    public void PagesMessage_NamesAKnownButton(string json, HardwareButton? expected)
    {
        // Act
        var message = ClientMessage.Parse(System.Text.Encoding.UTF8.GetBytes(json));

        // Assert
        message?.HardwareButton.ShouldBe(expected);
        (message is null).ShouldBe(expected is null);
    }

    private static async Task<TestWatch> StartOnLapsAsync()
    {
        return await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/hardware" });
    }

    private static string Describe(HardwareButtonInfo info)
    {
        return $"{info.Button} {info.Label} {(int)info.X!.Value},{(int)info.Y!.Value}";
    }

    private static ServiceProvider CreatePreview(PreviewWatch watch)
    {
        var services = new ServiceCollection();
        services.AddSingleton(TestWatchEvents.Unguarded);
        services.AddLogging(logging => logging.ClearProviders());
        PreviewEssentials.AddTo(services, watch);
        return services.BuildServiceProvider();
    }
}
