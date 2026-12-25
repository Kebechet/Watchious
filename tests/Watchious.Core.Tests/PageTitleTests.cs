using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Navigation;
using Xunit;

namespace Watchious.Core.Tests;

// https://github.com/Kebechet/Watchious/issues/113
public class PageTitleTests
{
    [Fact]
    public async Task TitleOfOnInitialized_IsInTheFirstBatch()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp("Workouts");

        // Act
        await app.StartAsync(host);

        // Assert
        host.Batches.Count.ShouldBe(1);
        Titles(host).ShouldBe(["Workouts"]);
    }

    [Fact]
    public async Task ChangedTitle_ChangesTheShownOne()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp("Workouts");
        await app.StartAsync(host);
        var page = app.Services.GetRequiredService<TitledPageState>().Page.ShouldNotBeNull();

        // Act
        page.Title = "Done";
        var changed = Titles(host);
        page.Title = "";

        // Assert
        changed.ShouldBe(["Done"]);
        Titles(host).ShouldBe([null]);
    }

    [Fact]
    public async Task EachPage_KeepsItsOwnTitle()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp("Workouts");
        await app.StartAsync(host);
        var state = app.Services.GetRequiredService<TitledPageState>();
        var navigation = app.Services.GetRequiredService<INavigation>();

        // Act
        state.Title = "Run";
        await navigation.GoToAsync("/titled");
        var opened = Titles(host);
        await navigation.GoBackAsync();

        // Assert
        opened.ShouldBe(["Workouts", "Run"]);
        Titles(host).ShouldBe(["Workouts"]);
    }

    private static WatchiousApp CreateApp(string title)
    {
        var builder = WatchiousApp.CreateBuilder()
            .UseWatchiousApp<TitledPage>()
            .AddRoute<TitledPage>("/")
            .AddRoute<TitledPage>("/titled");
        builder.Services.AddSingleton(new TitledPageState { Title = title });
        return builder.Build();
    }

    private static List<string?> Titles(RecordingHost host)
    {
        return host.LastTree.Descendants().Where(node => node.Type == "Page").Select(page => page.Attributes.GetValueOrDefault("Title")).ToList();
    }
}
