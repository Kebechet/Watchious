using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

public class PlatformLoggerTests
{
    [Fact]
    public void Log_WithAnException_WritesItUnderTheMessage()
    {
        // Arrange
        var provider = new RecordingPlatformLoggerProvider();
        var exception = new InvalidOperationException("Boom");

        // Act
        provider.CreateLogger("MyApp.HomePage").LogError(exception, "Saving {Item} failed.", "a note");

        // Assert
        var entry = provider.Entries.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Error);
        entry.Category.ShouldBe("MyApp.HomePage");
        entry.Text.ShouldBe($"Saving a note failed.\n{exception}");
    }

    [Fact]
    public void Log_LongerThanAnEntry_IsSplitAtLineEnds()
    {
        // Arrange
        var provider = new RecordingPlatformLoggerProvider { EntryBytes = 10 };

        // Act
        provider.CreateLogger("MyApp").LogInformation("first\r\nsecond\nthird");

        // Assert
        provider.Entries.Select(entry => entry.Text).ShouldBe(["first", "second", "third"]);
    }

    [Theory]
    [InlineData("0123456789abcdef", new[] { "0123456789", "abcdef" })]
    [InlineData("0123456789\nabcdef", new[] { "0123456789", "abcdef" })]
    [InlineData("0123456789", new[] { "0123456789" })]
    [InlineData("", new[] { "" })]
    public void Split_KeepsEveryPartWithinTheLimit(string text, string[] parts)
    {
        PlatformLoggerProvider.Split(text, 10).ShouldBe(parts);
    }

    [Fact]
    public void Split_TextOfSeveralBytesPerCharacter_CutsNoCharacterInHalf()
    {
        // Arrange
        var text = string.Concat(Enumerable.Repeat("é😀", 20));

        // Act
        var parts = PlatformLoggerProvider.Split(text, 10);

        // Assert
        string.Concat(parts).ShouldBe(text);
        parts.ShouldAllBe(part => Encoding.UTF8.GetByteCount(part) <= 10 && !part.Contains('�'));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void UseBuildDefaults_LogsDebugLinesInADebugBuildOnly(bool isDebugBuild, bool isDebugLogged)
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddProvider(new RecordingPlatformLoggerProvider()).UseBuildDefaults(isDebugBuild));
        using var provider = services.BuildServiceProvider();
        var loggers = provider.GetRequiredService<ILoggerFactory>();

        // Act
        var logger = loggers.CreateLogger("MyApp.HomePage");
        var rendererLogger = loggers.CreateLogger("Microsoft.AspNetCore.Components.RenderTree.Renderer");

        // Assert
        logger.IsEnabled(LogLevel.Debug).ShouldBe(isDebugLogged);
        logger.IsEnabled(LogLevel.Information).ShouldBeTrue();
        rendererLogger.IsEnabled(LogLevel.Debug).ShouldBeFalse();
    }

    private sealed record Entry(LogLevel Level, string Category, string Text);

    private sealed class RecordingPlatformLoggerProvider : PlatformLoggerProvider
    {
        public List<Entry> Entries { get; } = [];

        public int EntryBytes { get; init; } = int.MaxValue;

        protected override int MaxEntryBytes => EntryBytes;

        protected override void Write(LogLevel level, string category, string text)
        {
            Entries.Add(new Entry(level, category, text));
        }
    }
}
