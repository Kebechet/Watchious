using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Navigation;
using Xunit;

namespace Watchious.Core.Tests;

public class ModalPagesTests
{
    [Fact]
    public async Task PushModalAsync_OpensThePageOverTheOthers()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        await Navigation(app).GoToAsync("/detail/1");

        // Act
        await Navigation(app).PushModalAsync("/detail/2");

        // Assert
        Navigation(app).Stack.ShouldBe(["/", "/detail/1", "/detail/2"]);
        Navigation(app).ModalStack.ShouldBe(["/detail/2"]);
        ModalPages(host).ShouldBe([false, false, true]);
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task PushModalAsync_GivesThePageTheParameters()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;

        // Act
        await Navigation(app).PushModalAsync("/parameters", new Dictionary<string, object?> { ["Id"] = 5 });

        // Assert
        Navigation(app).ModalStack.ShouldBe(["/parameters"]);
        host.LastTree.Descendants().ShouldContain(node => node.Type == "Label" && node.Content.Contains('5'));
    }

    [Fact]
    public async Task PopModalAsync_ClosesTheLastModalPageAndThoseOpenedOnIt()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        await Navigation(app).PushModalAsync("/detail/1");
        await Navigation(app).GoToAsync("/detail/2");
        await Navigation(app).PushModalAsync("/detail/3");
        await Navigation(app).GoToAsync("/detail/4");
        await Navigation(app).GoToAsync("/detail/5");
        var opened = (Navigation(app).ModalStack, Modal: ModalPages(host));

        // Act
        await Navigation(app).PopModalAsync();
        var first = Navigation(app).Stack;
        await Navigation(app).PopModalAsync();
        var second = Navigation(app).Stack;
        await Navigation(app).PopModalAsync();

        // Assert
        opened.ModalStack.ShouldBe(["/detail/1", "/detail/3"]);
        opened.Modal.ShouldBe([false, true, false, true, false, false]);
        first.ShouldBe(["/", "/detail/1", "/detail/2"]);
        second.ShouldBe(["/"]);
        Navigation(app).Stack.ShouldBe(["/"]);
        Navigation(app).ModalStack.ShouldBeEmpty();
    }

    [Fact]
    public async Task PopModalAsync_WithoutAModalPage_KeepsThePages()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        await Navigation(app).GoToAsync("/detail/1");
        var batchCount = host.Batches.Count;

        // Act
        await Navigation(app).PopModalAsync();

        // Assert
        Navigation(app).Stack.ShouldBe(["/", "/detail/1"]);
        host.Batches.Count.ShouldBe(batchCount);
    }

    [Fact]
    public async Task GoBackAsync_ClosesTheModalPageOnTop()
    {
        // Arrange
        var (app, _) = await StartAsync();
        await using var disposeApp = app;
        await Navigation(app).PushModalAsync("/detail/1");
        await Navigation(app).GoToAsync("/detail/2");

        // Act
        await Navigation(app).GoBackAsync();
        var onModal = Navigation(app).Stack;
        await Navigation(app).GoBackAsync();

        // Assert
        onModal.ShouldBe(["/", "/detail/1"]);
        Navigation(app).Stack.ShouldBe(["/"]);
    }

    [Fact]
    public async Task NativeBack_OfAWholeSheet_ClosesItAndTellsTheApp()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var raised = new List<string>();
        await Navigation(app).PushModalAsync("/detail/1");
        Navigation(app).Navigated += OnNavigated;

        // Act
        await app.DispatchEventAsync(host.LastTree.Single("NavigationStack").Events["back"], "back", "1");
        Navigation(app).Navigated -= OnNavigated;

        // Assert
        raised.ShouldBe(["/detail/1 > /"]);
        ModalPages(host).ShouldBe([false]);

        void OnNavigated(object? sender, NavigatedEventArgs args)
        {
            raised.Add($"{args.PreviousRoute} > {args.Route}");
        }
    }

    [Fact]
    public async Task PageInPlaceOfAModalOne_IsModalToo()
    {
        // Arrange: such as the steps of an onboarding.
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        await Navigation(app).PushModalAsync("/detail/1");

        // Act
        await Navigation(app).GoToAsync("../detail/2");
        var replaced = ModalPages(host);
        await Navigation(app).GoToAsync("/detail/3");
        await Navigation(app).GoToAsync("../detail/4");

        // Assert
        replaced.ShouldBe([false, true]);
        Navigation(app).Stack.ShouldBe(["/", "/detail/2", "/detail/4"]);
        ModalPages(host).ShouldBe([false, true, false]);
    }

    [Fact]
    public async Task PushModalAsync_InPlaceOfTheOnlyPage_OpensTheRootPage()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;

        // Act
        await Navigation(app).PushModalAsync("../detail/2");

        // Assert
        Navigation(app).Stack.ShouldBe(["/detail/2"]);
        ModalPages(host).ShouldBe([false]);
    }

    [Theory]
    [InlineData("//detail/1")]
    [InlineData("..")]
    [InlineData("/nowhere")]
    public async Task PushModalAsync_RouteThatOpensNoPageOverTheOthers_Throws(string route)
    {
        // Arrange
        var (app, _) = await StartAsync();
        await using var disposeApp = app;

        // Act
        var pushModal = () => Navigation(app).PushModalAsync(route);

        // Assert
        await pushModal.ShouldThrowAsync<ArgumentException>();
        Navigation(app).Stack.ShouldBe(["/"]);
    }

    [Fact]
    public async Task PushModalForResultAsync_ReturnsWhatThePagePasses()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;

        // Act
        var chosen = Navigation(app).PushModalForResultAsync<string>("/detail/1");
        var modal = ModalPages(host);
        await Navigation(app).GoBackWithResultAsync("five");
        var closed = Navigation(app).PushModalForResultAsync<string>("/detail/1");
        await Navigation(app).GoToAsync("/detail/2");
        await Navigation(app).PopModalAsync();

        // Assert
        modal.ShouldBe([false, true]);
        (await chosen).ShouldBe("five");
        (await closed).ShouldBeNull();
    }

    [Fact]
    public async Task Restore_OpensModalPagesAsModalOnes()
    {
        // Arrange
        var (ended, _) = await StartAsync();
        await using var disposeEnded = ended;
        await Navigation(ended).PushModalAsync("/detail/1");
        await Navigation(ended).GoToAsync("/detail/2");
        var host = new RecordingHost();
        await using var app = CreateApp();
        var state = ended.SaveState();

        // Act
        app.RestoreState(state!);
        await app.StartAsync(host);

        // Assert
        state.ShouldBe("""{"pages":[{"route":"/"},{"route":"/detail/1","isModal":true},{"route":"/detail/2"}]}""");
        Navigation(app).ModalStack.ShouldBe(["/detail/1"]);
        ModalPages(host).ShouldBe([false, true, false]);
    }

    [Theory]
    [InlineData("watchos", "✕")]
    [InlineData("wearos", "‹")]
    public async Task Preview_ShowsTheCloseButtonOfASheet(string platform, string expected)
    {
        // Arrange
        var host = new GoldenHost("A modal page");
        await using var app = CreateApp();
        await app.StartAsync(host);
        await Navigation(app).PushModalAsync("/detail/1");
        using var page = new PreviewPage(platform);

        // Act
        ApplyAll();
        var first = Button();
        await Navigation(app).GoToAsync("/detail/2");
        ApplyAll();
        var second = Button();

        // Assert
        first.ShouldBe(expected);
        second.ShouldBe("‹");

        void ApplyAll()
        {
            foreach (var batch in GoldenFile.Parse(host.Text))
            {
                page.Apply(batch.Patches).ShouldBeNull();
            }
        }

        string Button()
        {
            return page.Evaluate("[...nodes.values()].filter((node) => node.type === 'NavigationStack')[0].element.back.textContent");
        }
    }

    private static INavigation Navigation(WatchiousApp app)
    {
        return app.Services.GetRequiredService<INavigation>();
    }

    private static List<bool> ModalPages(RecordingHost host)
    {
        return [.. host.LastTree.Single("NavigationStack").VisibleChildren.Select(page => page.Attributes.GetValueOrDefault("IsModal") == "true")];
    }

    private static async Task<(WatchiousApp App, RecordingHost Host)> StartAsync()
    {
        var host = new RecordingHost();
        var app = CreateApp();
        await app.StartAsync(host);
        return (app, host);
    }

    private static WatchiousApp CreateApp()
    {
        return WatchiousApp.CreateBuilder()
            .UseWatchiousApp<NavigationRootPage>()
            .AddRoute<NavigationRootPage>("/")
            .AddRoute<DetailPage>("/detail/{Id:int}")
            .AddRoute<ParametersPage>("/parameters/{Id:int?}")
            .Build();
    }
}
