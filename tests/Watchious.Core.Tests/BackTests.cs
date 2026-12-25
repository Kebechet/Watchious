using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Navigation;
using Xunit;

namespace Watchious.Core.Tests;

// What the user's way back does (https://github.com/Kebechet/Watchious/issues/120).
public sealed class BackTests : IAsyncDisposable
{
    private readonly EditorPageState _editor = new();
    private readonly RecordingErrorHandler _errors = new();
    private readonly RecordingHost _host = new();
    private readonly WatchiousApp _app;

    public BackTests()
    {
        _app = CreateBuilder().UseWatchiousApp<TitledPage>().AddRoute<TitledPage>("/").Build();
    }

    private INavigation Navigation => _app.Services.GetRequiredService<INavigation>();

    private UiNode TopPage => _host.LastTree.Descendants().Last(node => node.Type == "Page");

    public ValueTask DisposeAsync()
    {
        return _app.DisposeAsync();
    }

    [Fact]
    public async Task IsBackEnabled_GoesToTheHostWithThePage()
    {
        // Arrange
        _editor.IsBackEnabled = false;
        await _app.StartAsync(_host);
        var batchCount = _host.Batches.Count;

        // Act
        await Navigation.GoToAsync("/editor");

        // Assert
        _host.Batches.Count.ShouldBe(batchCount + 1);
        TopPage.Attribute("IsBackEnabled").ShouldBe("false");
    }

    [Fact]
    public async Task IsBackEnabled_ChangesWhileThePageIsOpen()
    {
        // Arrange
        await StartOnEditorAsync();
        var page = _editor.Page.ShouldNotBeNull();

        // Act
        page.IsBackEnabled = false;
        var disabled = TopPage.Attributes.GetValueOrDefault("IsBackEnabled");
        page.IsBackEnabled = true;

        // Assert
        disabled.ShouldBe("false");
        TopPage.Attributes.GetValueOrDefault("IsBackEnabled").ShouldBeNull();
    }

    [Fact]
    public async Task OnlyAPageThatHandlesBack_IsAsked()
    {
        // Arrange
        await StartOnEditorAsync();
        var editor = TopPage;

        // Act
        await Navigation.GoToAsync("/other");

        // Assert
        editor.Events.ShouldContainKey("backpressed");
        TopPage.Events.ShouldNotContainKey("backpressed");
    }

    [Fact]
    public async Task RootPage_IsNotAsked()
    {
        // Arrange
        _editor.IsBackEnabled = false;
        await using var app = CreateBuilder().UseWatchiousApp<EditorPage>().Build();

        // Act
        await app.StartAsync(_host);

        // Assert
        TopPage.Events.ShouldNotContainKey("backpressed");
        TopPage.Attribute("IsBackEnabled").ShouldBe("false");
    }

    [Theory]
    [InlineData(true, new[] { "/", "/editor" })]
    [InlineData(false, new[] { "/" })]
    public async Task AskedPage_DecidesWhetherItStays(bool staysOpen, string[] expectedStack)
    {
        // Arrange
        await StartOnEditorAsync();
        _editor.OnBack = () => Task.FromResult(staysOpen);

        // Act
        await PressBackAsync();

        // Assert
        Navigation.Stack.ShouldBe(expectedStack);
        _editor.AskedCount.ShouldBe(1);
    }

    [Fact]
    public async Task AskedPage_CanTakeItsTime_AndIsAskedOnlyOnce()
    {
        // Arrange
        await StartOnEditorAsync();
        var answer = new TaskCompletionSource<bool>();
        _editor.OnBack = () => answer.Task;

        // Act
        var first = PressBackAsync();
        var second = PressBackAsync();
        await second;
        var stackWhileAsked = Navigation.Stack;
        var textWhileAsked = TopPage.Single("Label").Content;
        answer.SetResult(false);
        await first;

        // Assert
        _editor.AskedCount.ShouldBe(1);
        stackWhileAsked.ShouldBe(["/", "/editor"]);
        textWhileAsked.ShouldBe("Asked 1");
        Navigation.Stack.ShouldBe(["/"]);
    }

    [Fact]
    public async Task AskedPage_IsAskedAgainAfterItStayed()
    {
        // Arrange
        await StartOnEditorAsync();
        _editor.OnBack = () => Task.FromResult(_editor.AskedCount == 1);

        // Act
        await PressBackAsync();
        await PressBackAsync();

        // Assert
        _editor.AskedCount.ShouldBe(2);
        Navigation.Stack.ShouldBe(["/"]);
    }

    [Fact]
    public async Task Answer_AfterAnotherPageOpened_ClosesNothing()
    {
        // Arrange
        await StartOnEditorAsync();
        var answer = new TaskCompletionSource<bool>();
        _editor.OnBack = () => answer.Task;
        var pressed = PressBackAsync();

        // Act
        await Navigation.GoToAsync("/other");
        answer.SetResult(false);
        await pressed;

        // Assert
        Navigation.Stack.ShouldBe(["/", "/editor", "/other"]);
    }

    [Fact]
    public async Task DisabledPage_IsNotAsked()
    {
        // Arrange
        await StartOnEditorAsync();
        _editor.Page.ShouldNotBeNull().IsBackEnabled = false;

        // Act
        await PressBackAsync();

        // Assert
        _editor.AskedCount.ShouldBe(0);
        Navigation.Stack.ShouldBe(["/", "/editor"]);
    }

    [Fact]
    public async Task App_ClosesAPageWithoutAskingIt()
    {
        // Arrange
        await StartOnEditorAsync();
        _editor.Page.ShouldNotBeNull().IsBackEnabled = false;
        _editor.OnBack = () => Task.FromResult(true);

        // Act
        await Navigation.GoBackAsync();

        // Assert
        Navigation.Stack.ShouldBe(["/"]);
        _editor.AskedCount.ShouldBe(0);
    }

    [Fact]
    public async Task PageThatFailsToAnswer_ShowsItsError_AndCanBeLeft()
    {
        // Arrange
        await StartOnEditorAsync();
        _editor.OnBack = () => throw new InvalidOperationException("Couldn't ask");

        // Act
        await PressBackAsync();

        // Assert
        Navigation.Stack.ShouldBe(["/", "/editor"]);
        _errors.Exceptions.ShouldHaveSingleItem().Message.ShouldBe("Couldn't ask");
        _host.Errors.ShouldHaveSingleItem();
        TopPage.Events.ShouldNotContainKey("backpressed");
    }

    [Fact]
    public async Task FailedPage_CanBeLeft_UntilTheUserRetries()
    {
        // Arrange
        await StartOnEditorAsync();
        var page = _editor.Page.ShouldNotBeNull();
        page.IsBackEnabled = false;
        _editor.OnBack = () => throw new InvalidOperationException("Couldn't ask");
        page.IsBackEnabled = true;
        _editor.IsBackEnabled = false;
        await PressBackAsync();
        var whileFailed = TopPage.Attributes.GetValueOrDefault("IsBackEnabled");

        // Act
        await _app.DispatchEventAsync(_host.Button("Retry").Events["click"], "click", null);

        // Assert
        whileFailed.ShouldBeNull();
        TopPage.Attribute("IsBackEnabled").ShouldBe("false");
        TopPage.Events.ShouldContainKey("backpressed");
    }

    [Fact]
    public async Task Navigating_CancelsTheUsersWayBack()
    {
        // Arrange
        await _app.StartAsync(_host);
        await Navigation.GoToAsync("/other");
        var targets = new List<string>();
        Navigation.Navigating += OnNavigating;

        // Act
        await GoBackNativelyAsync();
        var afterFirst = _host.LastTree.Single("NavigationStack").Attributes.GetValueOrDefault("CancelledBackCount");
        await GoBackNativelyAsync();
        var afterSecond = _host.LastTree.Single("NavigationStack").Attributes.GetValueOrDefault("CancelledBackCount");
        var stack = Navigation.Stack;
        Navigation.Navigating -= OnNavigating;
        await GoBackNativelyAsync();

        // Assert
        targets.ShouldBe(["/", "/"]);
        stack.ShouldBe(["/", "/other"]);
        (afterFirst, afterSecond).ShouldBe(("1", "2"));
        Navigation.Stack.ShouldBe(["/"]);

        void OnNavigating(object? sender, NavigatingEventArgs args)
        {
            targets.Add(args.TargetRoute);
            args.Cancel();
        }
    }

    [Fact]
    public async Task Navigating_CancelsTheAnswerOfAnAskedPage()
    {
        // Arrange
        await StartOnEditorAsync();
        Navigation.Navigating += Cancel;

        // Act
        await PressBackAsync();
        Navigation.Navigating -= Cancel;

        // Assert
        _editor.AskedCount.ShouldBe(1);
        Navigation.Stack.ShouldBe(["/", "/editor"]);

        static void Cancel(object? sender, NavigatingEventArgs args)
        {
            args.Cancel();
        }
    }

    private WatchiousAppBuilder CreateBuilder()
    {
        var builder = WatchiousApp.CreateBuilder().AddRoute<EditorPage>("/editor").AddRoute<FragmentPage>("/other");
        builder.Services.AddSingleton(_editor);
        builder.Services.AddSingleton<TitledPageState>();
        builder.Services.AddSingleton<RenderFragment>(_ => { });
        builder.Services.AddSingleton<IWatchiousErrorHandler>(_errors);
        return builder;
    }

    private async Task StartOnEditorAsync()
    {
        await _app.StartAsync(_host);
        await Navigation.GoToAsync("/editor");
    }

    private Task PressBackAsync()
    {
        return _app.DispatchEventAsync(TopPage.Events["backpressed"], "backpressed", null);
    }

    private Task GoBackNativelyAsync()
    {
        return _app.DispatchEventAsync(_host.LastTree.Single("NavigationStack").Events["back"], "back", "1");
    }
}
