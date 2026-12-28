using Microsoft.Extensions.Logging;

namespace Watchious.Samples.Counter;

public sealed class ProbeLogs : ILoggerProvider, ILogger
{
    public static event Action<string>? Written;

    public ILogger CreateLogger(string categoryName) => this;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (IsEnabled(logLevel))
        {
            Written?.Invoke(formatter(state, exception));
        }
    }

    public void Dispose()
    {
    }
}
