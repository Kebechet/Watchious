using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Navigation;
using Watchious.Samples.Counter.Resources;
using Xunit;

namespace Watchious.Core.Tests;

public class ErrorTests
{
    private readonly RecordingErrorHandler _handler = new();
    private readonly RecordingLoggerProvider _log = new();
    private readonly FailingPageState _state = new();

    [Theory]
    [InlineData("Throw", "Click failed")]
    [InlineData("Throw later", "Late click failed")]
    public async Task Click_ThatThrows_ShowsThePagesErrorAndReportsItOnce(string button, string message)
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp();
        await app.StartAsync(host);

        // Act
        await ClickAsync(app, host, button);

        // Assert
        TextsOf(host).ShouldBe(["Something went wrong", "Retry"]);
        host.LastTree.Descendants().ShouldContain(node => node.Type == "ScrollView");
        host.ReportedErrors.ShouldBeEmpty();
        _handler.Exceptions.ShouldHaveSingleItem().Message.ShouldBe(message);
        _log.Entries.Where(entry => entry.Level == LogLevel.Error).ShouldHaveSingleItem().Exception!.Message.ShouldBe(message);
    }

    [Fact]
    public async Task ErrorView_InADebugBuild_ShowsTheException()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp(isDebug: true);
        await app.StartAsync(host);

        // Act
        await ClickAsync(app, host, "Throw");

        // Assert
        var texts = TextsOf(host);
        texts[..3].ShouldBe(["Something went wrong", "Click failed", "Retry"]);
        texts[3].ShouldStartWith("System.InvalidOperationException: Click failed");
    }

    [Fact]
    public async Task OwnTexts_ComeFromTheAppsResources_InTheWatchsLanguage()
    {
        // Arrange
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("sk-SK");
        var host = new RecordingHost();
        await using var app = CreateBuilder(isDebug: false).UseWatchiousTexts<Strings>().Build();
        await app.StartAsync(host);

        // Act
        await ClickAsync(app, host, "Throw");

        // Assert
        TextsOf(host).ShouldBe(["Niečo sa pokazilo", "Skúsiť znova"]);
        host.LastTree.Single("NavigationStack").Attribute("ErrorText").ShouldBe("Niečo sa pokazilo");
        host.LastTree.Single("NavigationStack").Attribute("DismissText").ShouldBe("Zavrieť");
    }

    [Fact]
    public async Task OwnTexts_ThatTheAppDoesntHave_StayInEnglish()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateBuilder(isDebug: false).UseWatchiousTexts<ErrorTests>().Build();
        await app.StartAsync(host);

        // Act
        await ClickAsync(app, host, "Throw");

        // Assert
        TextsOf(host).ShouldBe(["Something went wrong", "Retry"]);
        host.LastTree.Single("NavigationStack").Attributes.ShouldNotContainKey("ErrorText");
    }

    [Fact]
    public async Task Retry_ShowsThePageAgainFromTheStart()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp();
        await app.StartAsync(host);
        await ClickAsync(app, host, "Count");
        await ClickAsync(app, host, "Throw");

        // Act
        await ClickAsync(app, host, "Retry");

        // Assert
        TextsOf(host).ShouldContain("Clicks: 0");
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task Back_FromAFailedPage_ShowsThePreviousPageWithItsState()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp();
        await app.StartAsync(host);
        await ClickAsync(app, host, "Count");
        _state.FailsToRender = true;
        var navigation = app.Services.GetRequiredService<INavigation>();
        await navigation.GoToAsync("/failing");
        host.Errors.ShouldHaveSingleItem();
        _state.FailsToRender = false;

        // Act
        await ClickAsync(app, host, "Back");
        await ClickAsync(app, host, "Count");

        // Assert
        navigation.CanGoBack.ShouldBeFalse();
        TextsOf(host).ShouldContain("Clicks: 2");
        host.Errors.ShouldBeEmpty();
        _handler.Exceptions.ShouldHaveSingleItem().Message.ShouldBe("Render failed");
    }

    [Fact]
    public async Task ErrorBoundary_OfAPage_KeepsTheRestOfThePage()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp();
        await app.StartAsync(host);
        await ClickAsync(app, host, "Count");

        // Act
        await ClickAsync(app, host, "Throw inside");

        // Assert
        TextsOf(host).ShouldBe(["Clicks: 1", "Count", "Throw", "Throw later", "Caught: Inner click failed"]);
        _handler.Exceptions.ShouldHaveSingleItem().Message.ShouldBe("Inner click failed");
    }

    // More than 100 are too many for Blazor, which then gives them to the host instead of the boundary.
    [Theory]
    [InlineData(2)]
    [InlineData(150)]
    public async Task ComponentsOfAPage_ThatFailAtOnce_ShowThePagesError(int count)
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateAppWith(FailingControls(count));

        // Act
        await app.StartAsync(host);

        // Assert
        TextsOf(host).ShouldContain("Retry");
        _handler.Exceptions.Count.ShouldBe(count);
    }

    [Fact]
    public async Task ErrorBoundary_WithSeveralComponentsThatFailAtOnce_ShowsItsErrorContent()
    {
        // Arrange
        RenderFragment content = builder =>
        {
            builder.OpenComponent<ErrorBoundary>(0);
            builder.AddComponentParameter(1, nameof(ErrorBoundary.ChildContent), FailingControls(3));
            builder.AddComponentParameter(2, nameof(ErrorBoundary.ErrorContent), (RenderFragment<Exception>)(_ => error => error.AddContent(0, "Caught")));
            builder.CloseComponent();
        };
        var host = new RecordingHost();
        await using var app = CreateAppWith(content);

        // Act
        await app.StartAsync(host);

        // Assert
        host.LastTree.Descendants().ShouldContain(node => node.Content == "Caught");
        _handler.Exceptions.Count.ShouldBe(3);
    }

    [Fact]
    public async Task ReportError_GoesToTheLogTheHandlersAndTheHost()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp();
        await app.StartAsync(host);
        var exception = new InvalidOperationException("Start-up failed");

        // Act
        app.ReportError(exception);

        // Assert
        host.ReportedErrors.ShouldBe([exception]);
        _handler.Exceptions.ShouldBe([exception]);
        _log.Entries.ShouldHaveSingleItem().Exception.ShouldBe(exception);
    }

    [Fact]
    public async Task ErrorHandler_ThatThrows_DoesNotStopTheOthers()
    {
        // Arrange
        var host = new RecordingHost();
        var builder = CreateBuilder(isDebug: false);
        builder.Services.AddSingleton<IWatchiousErrorHandler, ThrowingErrorHandler>();
        builder.Services.AddSingleton<IWatchiousErrorHandler>(_handler);
        await using var app = builder.Build();
        await app.StartAsync(host);

        // Act
        await ClickAsync(app, host, "Throw");

        // Assert
        _handler.Exceptions.ShouldHaveSingleItem().Message.ShouldBe("Click failed");
        _log.Entries.Select(entry => entry.Exception?.Message).ShouldBe(["Click failed", "The handler failed"]);
    }

    [Fact]
    public async Task ErrorHandler_ThatCannotBeCreated_DoesNotHideTheException()
    {
        // Arrange
        var host = new RecordingHost();
        var builder = CreateBuilder(isDebug: false);
        builder.Services.AddSingleton<IWatchiousErrorHandler>(_ => throw new InvalidOperationException("No handler"));
        await using var app = builder.Build();
        await app.StartAsync(host);

        // Act
        await ClickAsync(app, host, "Throw");

        // Assert
        TextsOf(host).ShouldContain("Something went wrong");
        _log.Entries.Select(entry => entry.Exception?.Message).ShouldBe(["Click failed", "No handler"]);
    }

    [Fact]
    public async Task AsyncVoidMethod_ThatThrowsLater_IsReportedOnce()
    {
        // Arrange
        var host = new RecordingHost();
        var download = new TaskCompletionSource();
        await using var app = CreateAppOfAsyncVoidPage(download);
        await app.StartAsync(host);
        await ClickAsync(app, host, "Download");

        // Act
        download.SetResult();
        var entry = await _log.WaitForAsync(entry => entry.Level == LogLevel.Error);

        // Assert
        entry.Exception!.Message.ShouldBe("Download failed");
        _handler.Exceptions.ShouldBe([entry.Exception]);
        host.ReportedErrors.ShouldBe([entry.Exception]);
        TextsOf(host).ShouldBe(["Download"]);
    }

    [Fact]
    public async Task AsyncVoidMethod_ThatThrowsAfterTheAppHasEnded_IsNotReported()
    {
        // Arrange
        var host = new RecordingHost();
        var download = new TaskCompletionSource();
        var app = CreateAppOfAsyncVoidPage(download);
        await app.StartAsync(host);
        await ClickAsync(app, host, "Download");
        await app.DisposeAsync();

        // Act
        download.SetResult();
        await Task.Delay(100, TestContext.Current.CancellationToken);

        // Assert
        _log.Entries.ShouldBeEmpty();
        host.ReportedErrors.ShouldBeEmpty();
    }

    private WatchiousApp CreateAppOfAsyncVoidPage(TaskCompletionSource download)
    {
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<AsyncVoidPage>();
        builder.Services.AddSingleton(download);
        builder.Services.AddSingleton<IWatchiousErrorHandler>(_handler);
        builder.Logging.AddProvider(_log);
        return builder.Build();
    }

    private WatchiousApp CreateAppWith(RenderFragment content)
    {
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<FragmentPage>();
        builder.Services.AddSingleton(content);
        builder.Services.AddSingleton<IWatchiousErrorHandler>(_handler);
        builder.Logging.AddProvider(_log);
        return builder.Build();
    }

    // Labels with a parameter that they don't have.
    private static RenderFragment FailingControls(int count)
    {
        return builder =>
        {
            foreach (var index in Enumerable.Range(0, count))
            {
                builder.OpenComponent<Label>(0);
                builder.AddComponentParameter(1, "Unknown", index);
                builder.CloseComponent();
            }
        };
    }

    private WatchiousApp CreateApp(bool isDebug = false)
    {
        var builder = CreateBuilder(isDebug);
        builder.Services.AddSingleton<IWatchiousErrorHandler>(_handler);
        return builder.Build();
    }

    private WatchiousAppBuilder CreateBuilder(bool isDebug)
    {
        var builder = WatchiousApp.CreateBuilder().AddRoute<FailingPage>("/failing").UseWatchiousApp<FailingPage>();
        builder.Services.AddSingleton(_state);
        builder.Services.AddSingleton(new PlatformBuild(isDebug));
        builder.Logging.AddProvider(_log);
        return builder;
    }

    private static Task ClickAsync(WatchiousApp app, RecordingHost host, string text)
    {
        return app.DispatchEventAsync(host.Button(text).Events["click"], "click", null);
    }

    private static List<string?> TextsOf(RecordingHost host)
    {
        return [.. host.LastTree.Descendants().Where(node => node.Type is "Label" or "Button").Select(node => node.Content)];
    }

    private sealed class ThrowingErrorHandler : IWatchiousErrorHandler
    {
        public void OnUnhandledException(Exception exception)
        {
            throw new InvalidOperationException("The handler failed");
        }
    }
}
