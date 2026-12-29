using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Navigation;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

// The counter sample is also what is tried on the watches with VoiceOver and TalkBack.
public class SamplePagesTests
{
    private static readonly string[] ControlsWithoutATextOfTheirOwn = ["Toggle", "Picker", "TextField", "Editor", "Image", "ProgressView", "Gauge", "ToolbarItem", "Button", "IconButton", "NavigationLink", "Slider", "Stepper", "Shape", "GraphicsView", "Chart"];

    public static TheoryData<string> PagesWithoutParameters =>
    [
        .. typeof(CounterApp).Assembly.GetTypes()
            .Where(type => !type.GetProperties().Any(property => property.IsDefined(typeof(EditorRequiredAttribute))))
            .SelectMany(type => type.GetCustomAttributes<RouteAttribute>())
            .Select(route => route.Template)
            .Where(route => !route.Contains('{')),
    ];

    [Theory]
    [MemberData(nameof(PagesWithoutParameters))]
    public async Task EveryPage_CanBeReadByScreenReaders(string route)
    {
        // Arrange
        await using var app = SampleApp.Create();
        var host = new RecordingHost();
        await app.StartAsync(host);

        // Act
        await app.Services.GetRequiredService<INavigation>().GoToAsync(route);

        // Assert
        host.Errors.ShouldBeEmpty();
        var page = host.LastTree.Descendants().Last(node => node.Type == "Page");
        Unnamed(page).ShouldBeEmpty();
        var scrolls = page.Descendants().Any(node => node.Type is "List" or "ScrollView");
        var hasHeading = page.Attributes.ContainsKey("Title") || page.Descendants().Any(node => node.Attributes.GetValueOrDefault("IsHeading") == "true");
        (hasHeading || !scrolls).ShouldBeTrue("The page's name isn't a heading.");
        page.Descendants().Where(node => node.Type is "List" or "Section").SelectMany(list => list.Children).Count(IsEmptyLabel).ShouldBe(0, "A list has an empty row.");
    }

    [Theory]
    [InlineData(0, "You tapped 0 times.")]
    [InlineData(1, "You tapped once.")]
    [InlineData(2, "You tapped 2 times.")]
    public async Task Summary_SaysHowOften(int count, string expected)
    {
        // Arrange, Act
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = $"/summary/{count}" });

        // Assert
        watch.Find<Label>(expected).IsShown.ShouldBeTrue();
    }

    [Fact]
    public async Task Workout_SaysWhatIsAllowed()
    {
        // Arrange, Act
        await using var appleWatch = await TestWatch.StartAsync(
            CounterApp.CreateWatchiousApp, new TestWatchOptions { Platform = WatchPlatform.watchOS, Route = "/workout" });
        await using var wearWatch = await TestWatch.StartAsync(
            CounterApp.CreateWatchiousApp, new TestWatchOptions { Platform = WatchPlatform.WearOS, Route = "/workout" });

        // Assert
        await appleWatch.WaitForAsync<Label>("Heart rate: the watch doesn't tell", cancellationToken: TestContext.Current.CancellationToken);
        appleWatch.Find<Label>("Workouts: not asked yet").IsShown.ShouldBeTrue();
        await wearWatch.WaitForAsync<Label>("Heart rate: not allowed", cancellationToken: TestContext.Current.CancellationToken);
        wearWatch.Find<Label>("Workouts: not allowed").IsShown.ShouldBeTrue();
    }

    private static bool IsEmptyLabel(UiNode node)
    {
        return node.Type == "Label" && string.IsNullOrEmpty(node.Content)
            && !node.Attributes.ContainsKey("Date") && !node.Attributes.ContainsKey("TimerStart");
    }

    // A stack with a Description speaks for what is in it.
    private static IEnumerable<string> Unnamed(UiNode node)
    {
        if (new[] { "Text", "Description", "Placeholder", "IsAccessibilityHidden" }.Any(name => !string.IsNullOrEmpty(node.Attributes.GetValueOrDefault(name))))
        {
            return [];
        }

        return ControlsWithoutATextOfTheirOwn.Contains(node.Type) ? [node.Type] : node.Children.SelectMany(Unnamed);
    }
}
