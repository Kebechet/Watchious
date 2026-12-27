using System.Globalization;

namespace Watchious.Controls;

// Blazor turns every element attribute value into a string with the current culture, and drops false
// booleans entirely, which would make IsEnabled="false" look like "not set" to the native host. Controls
// therefore format values themselves: booleans as "true"/"false", numbers culture-invariant.
internal static class ProtocolValue
{
    private const string DateFormat = "yyyy-MM-dd";
    private const string TimeFormat = "HH:mm:ss";

    public static string Of(bool value)
    {
        return value ? "true" : "false";
    }

    public static string? Of(double? value)
    {
        return value?.ToString(CultureInfo.InvariantCulture);
    }

    // A size a host can use: null, which leaves it to the platform, for one that isn't set or makes no sense.
    public static string? OfSize(double? value)
    {
        return value >= 0 && double.IsFinite(value.Value) ? Of(value) : null;
    }

    // For what is true unless a page says otherwise: not sent then.
    public static string? UnlessTrue(bool value)
    {
        return value ? null : Of(false);
    }

    public static string? UnlessEmpty(string? value)
    {
        return string.IsNullOrEmpty(value) ? null : value;
    }

    public static string Of(int value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    // Milliseconds since 1970.
    public static string Of(DateTimeOffset value)
    {
        return value.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
    }

    // As JavaScript's date and time inputs, Swift and Kotlin write them too.
    public static string Of(DateOnly value)
    {
        return value.ToString(DateFormat, CultureInfo.InvariantCulture);
    }

    public static string Of(TimeOnly value)
    {
        return value.ToString(TimeFormat, CultureInfo.InvariantCulture);
    }

    public static bool TryParseDate(string? value, out DateOnly result)
    {
        return DateOnly.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out result);
    }

    public static bool TryParseTime(string? value, out TimeOnly result)
    {
        return TimeOnly.TryParseExact(value, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out result);
    }

    public static bool TryParseInt(string? value, out int result)
    {
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
    }

    // Finite numbers only: a host never sends NaN or infinity for a value it computed.
    public static bool TryParseDouble(string? value, out double result)
    {
        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result) && double.IsFinite(result);
    }

    public static bool ToBool(string? value)
    {
        return string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
    }
}
