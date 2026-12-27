using System.Diagnostics.CodeAnalysis;

namespace Watchious.Glance;

/// <summary>A text of a complication: a string, or a time that the watch counts by itself.</summary>
/// <remarks>
/// <code>
/// return [new ComplicationEntry(ComplicationText.Countdown(departure)) { LongText = ComplicationText.Countdown(departure, "Bus in {0}") }];
/// </code>
/// </remarks>
public sealed record ComplicationText
{
    private const string TimePlace = "{0}";

    private ComplicationText(string text, DateTimeOffset? end, DateTimeOffset? start)
    {
        Text = text;
        End = end;
        Start = start;
    }

    // With {0} for the time, where there is one.
    internal string Text { get; }

    internal DateTimeOffset? End { get; }

    internal DateTimeOffset? Start { get; }

    /// <summary>A text that stays as it is.</summary>
    /// <param name="text">The text. Null for none.</param>
    /// <returns>The text of a complication, or null.</returns>
    [return: NotNullIfNotNull(nameof(text))]
    public static implicit operator ComplicationText?(string? text)
    {
        return text is null ? null : new ComplicationText(text, end: null, start: null);
    }

    /// <summary>The time that is left, such as 12:30, which the watch counts down to zero.</summary>
    /// <param name="end">What it counts to.</param>
    /// <param name="format">The text around the time, with {0} in the time's place.</param>
    /// <returns>The text of a complication.</returns>
    /// <exception cref="ArgumentException">The format doesn't have exactly one {0}.</exception>
    public static ComplicationText Countdown(DateTimeOffset end, string format = TimePlace)
    {
        CheckFormat(format);
        return new ComplicationText(format, end, start: null);
    }

    /// <summary>The time since a moment, such as 12:30, which the watch counts up.</summary>
    /// <param name="start">What it counts from.</param>
    /// <param name="format">The text around the time, with {0} in the time's place.</param>
    /// <returns>The text of a complication.</returns>
    /// <exception cref="ArgumentException">The format doesn't have exactly one {0}.</exception>
    public static ComplicationText Elapsed(DateTimeOffset start, string format = TimePlace)
    {
        CheckFormat(format);
        return new ComplicationText(format, end: null, start);
    }

    private static void CheckFormat(string format)
    {
        ArgumentNullException.ThrowIfNull(format);
        if (format.Split(TimePlace).Length != 2)
        {
            throw new ArgumentException($"The format \"{format}\" needs {TimePlace} once, for the time.", nameof(format));
        }
    }
}
