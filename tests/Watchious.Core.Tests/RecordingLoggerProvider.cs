using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Watchious.Core.Tests;

public sealed record LogEntry(string Category, LogLevel Level, string Message, Exception? Exception);

public sealed class RecordingLoggerProvider : ILoggerProvider
{
    private readonly ConcurrentQueue<LogEntry> _entries = new();

    public IReadOnlyList<LogEntry> Entries => [.. _entries];

    public async Task<LogEntry> WaitForAsync(Func<LogEntry, bool> isExpected)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        while (true)
        {
            var entry = _entries.FirstOrDefault(isExpected);
            if (entry is not null)
            {
                return entry;
            }

            await Task.Delay(20, timeout.Token);
        }
    }

    public ILogger CreateLogger(string categoryName)
    {
        return new RecordingLogger(categoryName, _entries);
    }

    public void Dispose()
    {
    }

    private sealed class RecordingLogger(string category, ConcurrentQueue<LogEntry> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            entries.Enqueue(new LogEntry(category, logLevel, formatter(state, exception), exception));
        }
    }
}
