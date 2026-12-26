using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Navigation;
using Xunit;

namespace Watchious.Core.Tests;

// Taps the host sends from what it shows before a batch reaches its screen, with a host that confirms batches later, as
// the SwiftUI and Compose hosts do: replaced handler ids keep working until then.
public class StaleTapTests
{
    [Fact]
    public async Task DoubleTap_OnARowThatOpensAPage_OpensItOnce()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var rowHandlerId = host.Button("Item 7").Events["click"];

        // Act
        await app.DispatchEventAsync(rowHandlerId, "click", null);
        await app.DispatchEventAsync(rowHandlerId, "click", null);
        host.ApplyPending();

        // Assert
        Stack(app).ShouldBe(["/", "/row/7"]);
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task TapOnASecondRow_BeforeTheFirstPageShows_IsIgnored()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var firstHandlerId = host.Button("Item 7").Events["click"];
        var secondHandlerId = host.Button("Item 8").Events["click"];

        // Act
        await app.DispatchEventAsync(firstHandlerId, "click", null);
        await app.DispatchEventAsync(secondHandlerId, "click", null);
        host.ApplyPending();

        // Assert
        Stack(app).ShouldBe(["/", "/row/7"]);
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task NativeBack_ThenATapOnTheRevealedPage_Works()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var addHandlerId = host.Button("+1").Events["click"];
        await app.DispatchEventAsync(host.Button("Item 7").Events["click"], "click", null);
        host.ApplyPending();
        var backHandlerId = host.Tree.Root.Single("NavigationStack").Events["back"];

        // Act
        await app.DispatchEventAsync(backHandlerId, "back", "1");
        await app.DispatchEventAsync(addHandlerId, "click", null);
        host.ApplyPending();

        // Assert
        Stack(app).ShouldBe(["/"]);
        host.Tree.Root.Descendants().Single(node => node.Type == "Label").Content.ShouldBe("Count: 1");
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task DoubleTap_OnBack_GoesBackOnce()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var navigation = app.Services.GetRequiredService<INavigation>();
        await navigation.GoToAsync("/row/7");
        await navigation.GoToAsync("/row/8");
        host.ApplyPending();
        var backHandlerId = host.Tree.Root.Descendants().Last(node => node.Type == "Button" && node.Content == "Back").Events["click"];

        // Act
        await app.DispatchEventAsync(backHandlerId, "click", null);
        await app.DispatchEventAsync(backHandlerId, "click", null);
        host.ApplyPending();

        // Assert
        Stack(app).ShouldBe(["/", "/row/7"]);
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task DoubleTap_OnADialogsButton_AnswersOnce()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var answer = app.Services.GetRequiredService<IDialogService>().DisplayAlertAsync("Delete?", "It is gone then.", "Delete", "Cancel");
        await host.WaitForBatchAsync();
        host.ApplyPending();
        var deleteHandlerId = host.Button("Delete").Events["click"];

        // Act
        await app.DispatchEventAsync(deleteHandlerId, "click", null);
        await app.DispatchEventAsync(deleteHandlerId, "click", null);
        host.ApplyPending();

        // Assert
        (await answer).ShouldBeTrue();
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task DoubleTap_OnAButtonThatSavesAndThenOpensAPage_OpensItOnce()
    {
        // Arrange
        var (app, host, state) = await StartSavingAsync();
        await using var disposeApp = app;

        // Act
        var taps = await TapTwiceWhileSavingAsync(app, host, state);
        state.Saved.SetResult();
        await taps;

        // Assert
        state.SaveCount.ShouldBe(2);
        Stack(app).ShouldBe(["/saving", "/detail/7"]);
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task DoubleTap_OnAButtonThatSavesAndThenGoesBack_GoesBackOnce()
    {
        // Arrange
        var (app, host, state) = await StartSavingAsync();
        await using var disposeApp = app;
        state.RoutesAfterSave = [".."];
        var navigation = app.Services.GetRequiredService<INavigation>();
        await navigation.GoToAsync("/detail/1");
        await navigation.GoToAsync("/saving");
        host.ApplyPending();

        // Act
        var taps = await TapTwiceWhileSavingAsync(app, host, state);
        state.Saved.SetResult();
        await taps;

        // Assert
        Stack(app).ShouldBe(["/saving", "/detail/1"]);
    }

    [Fact]
    public async Task HandlerThatOpensSeveralPages_OpensThemAll()
    {
        // Arrange
        var (app, host, state) = await StartSavingAsync();
        await using var disposeApp = app;
        state.RoutesAfterSave = ["/detail/1", "/detail/2", "../detail/3", "..", "/detail/4"];
        state.Saved.SetResult();

        // Act
        await app.DispatchEventAsync(host.Button("Save").Events["click"], "click", null);

        // Assert
        Stack(app).ShouldBe(["/saving", "/detail/1", "/detail/4"]);
    }

    [Fact]
    public async Task HandlerThatEndsAfterTheUserLeftItsPage_DoesNotNavigate()
    {
        // Arrange
        var (app, host, state) = await StartSavingAsync();
        await using var disposeApp = app;
        await app.Services.GetRequiredService<INavigation>().GoToAsync("/saving");
        host.ApplyPending();
        var save = app.DispatchEventAsync(host.Tree.Root.Descendants().Last(node => node.Content == "Save").Events["click"], "click", null);

        // Act
        await app.DispatchEventAsync(host.Tree.Root.Single("NavigationStack").Events["back"], "back", "1");
        state.Saved.SetResult();
        await save;

        // Assert
        Stack(app).ShouldBe(["/saving"]);
    }

    [Fact]
    public async Task HandlerThatGotAResult_NavigatesOnFromItsPage()
    {
        // Arrange
        var (app, host, state) = await StartSavingAsync();
        await using var disposeApp = app;
        state.RouteAfterChoice = "/detail/7";
        state.Parameters = new() { ["Goal"] = new ParametersPage.NamedGoal("Steps") };
        var choose = app.DispatchEventAsync(host.Button("Choose").Events["click"], "click", null);
        await host.WaitForBatchAsync();
        host.ApplyPending();

        // Act
        await app.DispatchEventAsync(host.Tree.Root.Descendants().Last(node => node.Content == "Choose").Events["click"], "click", null);
        await choose;
        host.ApplyPending();

        // Assert
        Stack(app).ShouldBe(["/saving", "/detail/7"]);
        host.Tree.Root.Descendants().First(node => node.Type == "Label").Content.ShouldBe("Chosen: Steps");
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task WorkThatGoesOnAfterItsHandlerEnded_NavigatesFromAnyPage()
    {
        // Arrange
        var (app, host, state) = await StartSavingAsync();
        await using var disposeApp = app;
        await app.DispatchEventAsync(host.Button("Start").Events["click"], "click", null);
        await app.Services.GetRequiredService<INavigation>().GoToAsync("/detail/1");

        // Act
        state.Saved.SetResult();
        await state.Background;

        // Assert
        Stack(app).ShouldBe(["/saving", "/detail/1", "/detail/7"]);
    }

    // The task inside completes with both handlers.
    private static async Task<Task> TapTwiceWhileSavingAsync(WatchiousApp app, DeferredHost host, SavingPageState state)
    {
        var saveHandlerId = host.Tree.Root.Descendants().Last(node => node.Content == "Save").Events["click"];
        var first = app.DispatchEventAsync(saveHandlerId, "click", null);
        var second = app.DispatchEventAsync(saveHandlerId, "click", null);
        // They may start later, on another thread. Else the first could end, and open its page, before the second one starts.
        while (state.SaveCount < 2)
        {
            await Task.Delay(1, TestContext.Current.CancellationToken);
        }

        first.IsCompleted.ShouldBeFalse();
        second.IsCompleted.ShouldBeFalse();
        return Task.WhenAll(first, second);
    }

    private static async Task<(WatchiousApp App, DeferredHost Host, SavingPageState State)> StartSavingAsync()
    {
        var host = new DeferredHost();
        var state = new SavingPageState();
        var builder = WatchiousApp.CreateBuilder()
            .UseWatchiousApp<SavingPage>()
            .AddRoute<SavingPage>("/saving")
            .AddRoute<ParametersPage>("/parameters")
            .AddRoute<DetailPage>("/detail/{Id:int}");
        builder.Services.AddSingleton(state);
        var app = builder.Build();
        await app.StartAsync(host);
        host.ApplyPending();
        return (app, host, state);
    }

    private static async Task<(WatchiousApp App, DeferredHost Host)> StartAsync()
    {
        var host = new DeferredHost();
        var app = WatchiousApp.CreateBuilder()
            .UseWatchiousApp<RowsRootPage>()
            .AddRoute<RowDetailPage>("/row/{Id:int}")
            .Build();
        await app.StartAsync(host);
        host.ApplyPending();
        host.Errors.ShouldBeEmpty();
        return (app, host);
    }

    private static IReadOnlyList<string> Stack(WatchiousApp app)
    {
        return app.Services.GetRequiredService<INavigation>().Stack;
    }
}
