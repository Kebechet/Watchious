using System.Runtime.ExceptionServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

// Not in parallel with other tests: every app of the process gets AppDomain.UnhandledException.
[CollectionDefinition(nameof(ProcessEndTests), DisableParallelization = true)]
[Collection(nameof(ProcessEndTests))]
public class ProcessEndTests
{
    private readonly RecordingErrorHandler _handler = new();
    private readonly RecordingLoggerProvider _log = new();

    [Fact]
    public async Task ExceptionThatEndsTheProcess_ReachesTheLogAndTheHandlersOnce()
    {
        // Arrange
        var host = new RecordingHost();
        var app = CreateApp();
        await app.StartAsync(host);
        var exception = new InvalidOperationException("Thread failed");

        // Act
        ExceptionHandling.RaiseAppDomainUnhandledExceptionEvent(exception);
        ExceptionHandling.RaiseAppDomainUnhandledExceptionEvent(exception);

        // Assert
        _handler.Exceptions.ShouldBe([exception]);
        _log.Entries.ShouldHaveSingleItem().Exception.ShouldBe(exception);
        host.ReportedErrors.ShouldBeEmpty();
        await app.DisposeAsync();
    }

    [Fact]
    public async Task ExceptionThatEndsTheProcess_AfterTheAppHasEnded_IsNotReported()
    {
        // Arrange
        var app = CreateApp();
        await app.StartAsync(new RecordingHost());
        await app.DisposeAsync();

        // Act
        ExceptionHandling.RaiseAppDomainUnhandledExceptionEvent(new InvalidOperationException("Thread failed"));

        // Assert
        _handler.Exceptions.ShouldBeEmpty();
        _log.Entries.ShouldBeEmpty();
    }

    private WatchiousApp CreateApp()
    {
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<StaticPage>();
        builder.Services.AddSingleton<IWatchiousErrorHandler>(_handler);
        builder.Logging.AddProvider(_log);
        return builder.Build();
    }
}
