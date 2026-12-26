using System.Text;
using Microsoft.Extensions.Logging;

namespace Watchious.Hosting;

/// <summary>
/// The base of the hosts' log providers. A host only writes a finished text; an exception follows its message, as the console
/// logger prints it.
/// </summary>
public abstract class PlatformLoggerProvider : ILoggerProvider
{
    /// <summary>How long an entry may be.</summary>
    /// <remarks>
    /// The platform cuts longer entries off without a word, so a longer text, such as a stack trace, takes several.
    /// </remarks>
    protected virtual int MaxEntryBytes => int.MaxValue;

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName)
    {
        return new PlatformLogger(this, categoryName);
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }

    /// <summary>Writes one entry to the platform's log.</summary>
    /// <param name="level">How serious the entry is.</param>
    /// <param name="category">The logger's category, such as the name of a class.</param>
    /// <param name="text">The finished text, no longer than MaxEntryBytes.</param>
    protected abstract void Write(LogLevel level, string category, string text);

    // At line ends where there are any, so that a stack trace stays readable.
    internal static List<string> Split(string text, int maxBytes)
    {
        var parts = new List<string>();
        var rest = text.AsSpan();
        while (Encoding.UTF8.GetByteCount(rest) > maxBytes)
        {
            var length = CountChars(rest, maxBytes);
            var lineEnd = rest[..(length + 1)].LastIndexOf('\n');
            if (lineEnd > 0)
            {
                parts.Add(rest[..lineEnd].TrimEnd('\r').ToString());
                rest = rest[(lineEnd + 1)..];
            }
            else
            {
                parts.Add(rest[..length].ToString());
                rest = rest[length..];
            }
        }

        parts.Add(rest.ToString());
        return parts;
    }

    private static int CountChars(ReadOnlySpan<char> text, int maxBytes)
    {
        var bytes = 0;
        var chars = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            bytes += rune.Utf8SequenceLength;
            if (bytes > maxBytes)
            {
                break;
            }

            chars += rune.Utf16SequenceLength;
        }

        return chars;
    }

    private sealed class PlatformLogger(PlatformLoggerProvider provider, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return logLevel != LogLevel.None;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            var text = formatter(state, exception);
            if (exception is not null)
            {
                text = string.IsNullOrEmpty(text) ? exception.ToString() : $"{text}\n{exception}";
            }

            foreach (var part in Split(text, provider.MaxEntryBytes))
            {
                provider.Write(logLevel, category, part);
            }
        }
    }
}
