using System.ComponentModel;
using System.Globalization;

namespace Watchious.Navigation;

/// <summary>Formats route parameters for the generated Routes helpers, and parses them back.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class RouteValue
{
    private static readonly Dictionary<Type, Func<string, object?>> Parsers = new()
    {
        [typeof(string)] = text => text,
        [typeof(int)] = text => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null,
        [typeof(long)] = text => long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null,
        [typeof(bool)] = text => bool.TryParse(text, out var value) ? value : null,
        [typeof(double)] = text => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null,
        [typeof(float)] = text => float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null,
        [typeof(decimal)] = text => decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ? value : null,
        [typeof(Guid)] = text => Guid.TryParse(text, out var value) ? value : null,
        [typeof(DateTime)] = text => DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var value) ? value : null,
        [typeof(DateOnly)] = text => DateOnly.TryParse(text, CultureInfo.InvariantCulture, out var value) ? value : null,
        [typeof(TimeOnly)] = text => TimeOnly.TryParse(text, CultureInfo.InvariantCulture, out var value) ? value : null,
    };

    /// <summary>A parameter's value as a part of a route.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The text, escaped for a route.</returns>
    public static string Format(string value)
    {
        return Uri.EscapeDataString(value);
    }

    /// <summary>A parameter's value as a part of a route.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The text.</returns>
    public static string Format(int value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>A parameter's value as a part of a route.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The text.</returns>
    public static string Format(long value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>A parameter's value as a part of a route.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The text.</returns>
    public static string Format(double value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>A parameter's value as a part of a route.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The text.</returns>
    public static string Format(float value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>A parameter's value as a part of a route.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The text.</returns>
    public static string Format(decimal value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>A parameter's value as a part of a route.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The text.</returns>
    public static string Format(bool value)
    {
        return value ? "true" : "false";
    }

    /// <summary>A parameter's value as a part of a route.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The text.</returns>
    public static string Format(Guid value)
    {
        return value.ToString("D");
    }

    /// <summary>A parameter's value as a part of a route.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The text.</returns>
    public static string Format(DateTime value)
    {
        // The round-trip format keeps the fractions of a second and the kind (UTC, local).
        return Uri.EscapeDataString(value.ToString("o", CultureInfo.InvariantCulture));
    }

    // Null when the text isn't of the type, or the type can't be in a route.
    internal static object? Parse(Type type, string text)
    {
        return Parsers.GetValueOrDefault(type)?.Invoke(text);
    }
}
