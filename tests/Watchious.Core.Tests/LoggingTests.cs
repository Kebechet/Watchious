using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

public class LoggingTests
{
    [Fact]
    public async Task Start_PageInjectsALogger_RendersWithoutAnySetup()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = WatchiousApp.CreateBuilder().UseWatchiousApp<LoggingPage>().Build();

        // Act
        await app.StartAsync(host);

        // Assert
        host.Errors.ShouldBeEmpty();
        host.LastTree.Descendants().Single(node => node.Type == "Label").Content.ShouldBe("Logged");
    }

    [Fact]
    public async Task Logging_AddProvider_GetsThePagesLogs()
    {
        // Arrange
        var provider = new RecordingLoggerProvider();
        var builder = WatchiousApp.CreateBuilder();
        builder.Logging.AddProvider(provider);
        await using var app = builder.UseWatchiousApp<LoggingPage>().Build();

        // Act
        await app.StartAsync(new RecordingHost());

        // Assert
        var entry = provider.Entries.Single(entry => entry.Category == typeof(LoggingPage).FullName);
        entry.Level.ShouldBe(LogLevel.Information);
        entry.Message.ShouldBe("The page was opened.");
    }

    [Fact]
    public async Task Logging_SetMinimumLevel_DropsLowerLogs()
    {
        // Arrange
        var provider = new RecordingLoggerProvider();
        var builder = WatchiousApp.CreateBuilder();
        builder.Logging.AddProvider(provider).SetMinimumLevel(LogLevel.Warning);
        await using var app = builder.UseWatchiousApp<LoggingPage>().Build();

        // Act
        await app.StartAsync(new RecordingHost());

        // Assert
        provider.Entries.ShouldBeEmpty();
    }
}
