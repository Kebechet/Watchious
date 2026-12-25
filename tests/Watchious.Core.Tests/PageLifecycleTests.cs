using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Navigation;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class PageLifecycleTests : IAsyncLifetime
{
    private readonly LifecycleScript _script = new();
    private readonly RecordingErrorHandler _errors = new();
    private readonly RecordingHost _host = new();
    private readonly WatchiousApp _app;
    private readonly INavigation _navigation;

    public PageLifecycleTests()
    {
        _app = CreateApp();
        _navigation = _app.Services.GetRequiredService<INavigation>();
        _navigation.Navigated += OnNavigated;
    }

    public async ValueTask InitializeAsync()
    {
        await _app.StartAsync(_host);
    }

    public async ValueTask DisposeAsync()
    {
        _navigation.Navigated -= OnNavigated;
        await _app.DisposeAsync();
    }

    [Fact]
    public void FirstPage_AppearsAfterItIsInitializedAndBeforeItIsDrawn()
    {
        // Assert
        _script.TakeCalls(withRendering: true).ShouldBe(["root initialized", "root appearing", "root rendered"]);
        _host.Batches.Count.ShouldBe(1);
        ShownData().ShouldBe("old");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OpenedPage_AppearsAfterTheOneItCoversDisappeared(bool byTap)
    {
        // Arrange
        _script.TakeCalls();

        // Act
        await (byTap ? ClickAsync("Open") : _navigation.GoToAsync("/page/detail"));

        // Assert
        _script.TakeCalls().ShouldBe(["navigated / to /page/detail", "root disappearing", "detail initialized", "detail appearing"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PageBelow_AppearsWhenTheTopOneIsClosed(bool natively)
    {
        // Arrange
        await _navigation.GoToAsync("/page/detail");
        _script.TakeCalls();

        // Act
        await (natively ? GoBackNativelyAsync(1) : _navigation.GoBackAsync());

        // Assert
        _script.TakeCalls().ShouldBe(["navigated /page/detail to /", "detail disappearing", "root appearing", "detail disposed"]);
    }

    [Fact]
    public async Task PageBelow_ShowsWhatTheClosedOneSavedInTheSameBatch()
    {
        // Arrange
        await _navigation.GoToAsync("/page/detail");
        _script.Actions["detail disappearing"] = () =>
        {
            _script.Data = "new";
            return Task.CompletedTask;
        };
        var batches = _host.Batches.Count;

        // Act
        await GoBackNativelyAsync(1);

        // Assert
        ShownData().ShouldBe("new");
        _host.Batches.Count.ShouldBe(batches + 1);
    }

    [Fact]
    public async Task PagesBetween_NeitherAppearNorDisappear()
    {
        // Arrange
        await _navigation.GoToAsync("/page/first");
        await _navigation.GoToAsync("/page/second");
        _script.TakeCalls();

        // Act
        await _navigation.GoBackToRootAsync();

        // Assert
        _script.TakeCalls().Order().ShouldBe(["first disposed", "navigated /page/second to /", "root appearing", "second disappearing", "second disposed"]);
    }

    [Fact]
    public async Task StackThatDoesntChange_CallsNothing()
    {
        // Arrange
        await _navigation.GoToAsync("/page/detail");
        _script.TakeCalls();

        // Act
        await _app.OpenRouteAsync("/page/detail");
        await GoBackNativelyAsync(2);

        // Assert
        _script.TakeCalls(withRendering: true).ShouldBeEmpty();
    }

    [Fact]
    public async Task RestoredPages_OnlyTheTopOneAppears()
    {
        // Arrange
        await _navigation.GoToAsync("/page/detail");
        var state = _app.SaveState().ShouldNotBeNull();
        await using var app = CreateApp();
        app.RestoreState(state);
        _script.TakeCalls();

        // Act
        await app.StartAsync(new RecordingHost());

        // Assert
        _script.TakeCalls().ShouldBe(["root initialized", "detail initialized", "detail appearing"]);
    }

    [Fact]
    public async Task AsyncLoad_ShowsWhenItIsDone()
    {
        // Arrange
        var load = new TaskCompletionSource();
        await _navigation.GoToAsync("/page/detail");
        _script.Actions["root appearing"] = () => load.Task;
        await _navigation.GoBackAsync();
        ShownData().ShouldBe("old");
        _script.Data = "new";

        // Act
        load.SetResult();

        // Assert
        await WaitUntilAsync(() => _host.Read(_ => ShownData()) == "new");
    }

    [Fact]
    public async Task OnAppearing_CanOpenAnotherPage()
    {
        // Arrange
        _script.Actions["login appearing"] = () => _navigation.GoToAsync("/page/home");
        _script.TakeCalls();

        // Act
        await _navigation.GoToAsync("/page/login");

        // Assert
        _script.TakeCalls().ShouldBe(
        [
            "navigated / to /page/login", "root disappearing", "login initialized", "login appearing",
            "navigated /page/login to /page/home", "login disappearing", "home initialized", "home appearing",
        ]);
        _navigation.Stack.ShouldBe(["/", "/page/login", "/page/home"]);
    }

    [Fact]
    public async Task OnDisappearing_CanCloseThePageThatWasOpened()
    {
        // Arrange
        _script.Actions["root disappearing"] = () => _navigation.GoBackAsync();
        _script.TakeCalls();

        // Act
        await _navigation.GoToAsync("/page/detail");

        // Assert
        _navigation.Stack.ShouldBe(["/"]);
        _script.TakeCalls().ShouldBe(["navigated / to /page/detail", "root disappearing", "navigated /page/detail to /", "root appearing"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PageThatFailsToAppear_ShowsItsErrorUntilRetry(bool atOnce)
    {
        // Arrange
        await _navigation.GoToAsync("/page/detail");
        _script.Actions["root appearing"] = atOnce ? () => throw new InvalidOperationException("No data") : FailLaterAsync;

        // Act
        await _navigation.GoBackAsync();

        // Assert
        await WaitUntilAsync(() => _host.Read(tree => tree.Descendants().Any(node => node.Content == "Retry")));
        _errors.Exceptions.ShouldHaveSingleItem().Message.ShouldBe("No data");

        // Act
        _script.Actions.Clear();
        _script.TakeCalls();
        await ClickAsync("Retry");

        // Assert
        _script.TakeCalls().ShouldBe(["root initialized", "root appearing"]);
        ShownData().ShouldBe("old");
    }

    [Fact]
    public async Task FailedPage_IsOnlyDisposed()
    {
        // Arrange
        await _navigation.GoToAsync("/page/detail");
        _script.TakeCalls();

        // Act
        await ClickAsync("Fail");
        await _navigation.GoBackAsync();

        // Assert
        _script.TakeCalls().ShouldBe(["detail disposed", "navigated /page/detail to /", "root appearing"]);
    }

    [Fact]
    public async Task CoveredPageThatFails_DoesntAppearWhenItIsBackOnTop()
    {
        // Arrange
        _script.Actions["root disappearing"] = FailLaterAsync;
        await _navigation.GoToAsync("/page/detail");
        await WaitUntilAsync(() => _errors.Exceptions.Count > 0);
        _script.TakeCalls();

        // Act
        await _navigation.GoBackAsync();

        // Assert
        _script.TakeCalls().ShouldBe(["navigated /page/detail to /", "detail disappearing", "detail disposed"]);
        _host.LastTree.Descendants().ShouldContain(node => node.Content == "Retry");
    }

    [Theory]
    [InlineData("appearing")]
    [InlineData("disappearing")]
    public async Task ErrorOfAPageThatIsClosedByNow_IsReported(string call)
    {
        // Arrange
        var work = new TaskCompletionSource();
        _script.Actions[$"detail {call}"] = () => work.Task;
        await _navigation.GoToAsync("/page/detail");
        await _navigation.GoBackAsync();

        // Act
        work.SetException(new InvalidOperationException("Too late"));

        // Assert
        await WaitUntilAsync(() => _errors.Exceptions.Count > 0);
        _errors.Exceptions.ShouldHaveSingleItem().Message.ShouldBe("Too late");
        ShownData().ShouldBe("old");
    }

    [Fact]
    public async Task WorkThatThePageCancels_IsNoError()
    {
        // Arrange
        using var cancellation = new CancellationTokenSource();
        var isCancelled = false;
        _script.Actions["detail appearing"] = async () =>
        {
            try
            {
                await Task.Delay(Timeout.Infinite, cancellation.Token);
            }
            finally
            {
                isCancelled = true;
            }
        };
        _script.Actions["detail disappearing"] = cancellation.CancelAsync;
        await _navigation.GoToAsync("/page/detail");

        // Act
        await _navigation.GoBackAsync();

        // Assert
        await WaitUntilAsync(() => isCancelled);
        await _navigation.GoToAsync("/page/other");
        _errors.Exceptions.ShouldBeEmpty();
        _host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task HostThatGoesAway_LetsThePageDisappearBeforeItIsDisposed()
    {
        // Arrange
        await _navigation.GoToAsync("/page/detail");
        _script.TakeCalls();

        // Act
        await _app.DetachAsync(_host);

        // Assert
        _script.TakeCalls().ShouldBe(["detail disappearing", "root disposed", "detail disposed"]);

        // Act
        await _app.StartAsync(new RecordingHost());

        // Assert
        _script.TakeCalls().ShouldBe(["root initialized", "detail initialized", "detail appearing"]);
    }

    [Fact]
    public async Task NavigatedHandlerThatThrows_DoesntStopTheNavigation()
    {
        // Arrange
        EventHandler<NavigatedEventArgs> fail = (_, _) => throw new InvalidOperationException("The handler threw.");
        _navigation.Navigated += fail;

        // Act
        await _navigation.GoToAsync("/page/detail");

        // Assert
        _navigation.Navigated -= fail;
        _host.LastTree.Descendants().Count(node => node.Type == "Page").ShouldBe(2);
        _errors.Exceptions.ShouldHaveSingleItem().Message.ShouldBe("The handler threw.");
    }

    private WatchiousApp CreateApp()
    {
        var builder = WatchiousApp.CreateBuilder()
            .UseWatchiousApp<LifecyclePage>()
            .AddRoute<LifecyclePage>("/")
            .AddRoute<LifecyclePage>("/page/{Name}");
        builder.Services.AddSingleton(_script);
        builder.Services.AddSingleton<IWatchiousErrorHandler>(_errors);
        return builder.Build();
    }

    private void OnNavigated(object? sender, NavigatedEventArgs args)
    {
        _script.Calls.Add($"navigated {args.PreviousRoute} to {args.Route}");
    }

    private Task ClickAsync(string text)
    {
        var button = _host.LastTree.Descendants().Last(node => node.Type == "Button" && node.Content == text);
        return _app.DispatchEventAsync(button.Events["click"], "click", null);
    }

    private Task GoBackNativelyAsync(int remainingPages)
    {
        var stack = _host.LastTree.Single("NavigationStack");
        return _app.DispatchEventAsync(stack.Events["back"], "back", $"{remainingPages}");
    }

    private string? ShownData()
    {
        return _host.LastTree.Descendants().First(node => node.Type == "Label").Content;
    }

    private static async Task FailLaterAsync()
    {
        await Task.Yield();
        throw new InvalidOperationException("No data");
    }

    private static async Task WaitUntilAsync(Func<bool> isTrue)
    {
        for (var attempt = 0; attempt < 200 && !isTrue(); attempt++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        isTrue().ShouldBeTrue();
    }
}
