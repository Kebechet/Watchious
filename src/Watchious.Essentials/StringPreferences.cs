using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Watchious.Essentials;

/// <summary>Preferences for a platform's own storage, which keeps texts.</summary>
/// <remarks>
/// Stores every value as a culture-invariant string, so a value written in one language reads back in another, and both
/// platforms keep the same format.
/// </remarks>
public abstract class StringPreferences : IPreferences
{
    /// <inheritdoc />
    public abstract bool ContainsKey(string key);

    /// <inheritdoc />
    public abstract void Remove(string key);

    /// <inheritdoc />
    public abstract void Clear();

    /// <inheritdoc />
    [return: NotNullIfNotNull(nameof(defaultValue))]
    public string? Get(string key, string? defaultValue)
    {
        return GetString(key) ?? defaultValue;
    }

    /// <inheritdoc />
    public bool Get(string key, bool defaultValue)
    {
        return bool.TryParse(GetString(key), out var value) ? value : defaultValue;
    }

    /// <inheritdoc />
    public int Get(string key, int defaultValue)
    {
        return int.TryParse(GetString(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : defaultValue;
    }

    /// <inheritdoc />
    public long Get(string key, long defaultValue)
    {
        return long.TryParse(GetString(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : defaultValue;
    }

    /// <inheritdoc />
    public double Get(string key, double defaultValue)
    {
        return double.TryParse(GetString(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : defaultValue;
    }

    /// <inheritdoc />
    public void Set(string key, string? value)
    {
        if (value is null)
        {
            Remove(key);
            return;
        }

        SetString(key, value);
    }

    /// <inheritdoc />
    public void Set(string key, bool value)
    {
        SetString(key, value ? "true" : "false");
    }

    /// <inheritdoc />
    public void Set(string key, int value)
    {
        SetString(key, value.ToString(CultureInfo.InvariantCulture));
    }

    /// <inheritdoc />
    public void Set(string key, long value)
    {
        SetString(key, value.ToString(CultureInfo.InvariantCulture));
    }

    /// <inheritdoc />
    public void Set(string key, double value)
    {
        SetString(key, value.ToString("R", CultureInfo.InvariantCulture));
    }

    /// <summary>Reads a stored text.</summary>
    /// <param name="key">The value's name.</param>
    /// <returns>The text, or null when there is none.</returns>
    protected abstract string? GetString(string key);

    /// <summary>Stores a text.</summary>
    /// <param name="key">The value's name.</param>
    /// <param name="value">The text.</param>
    protected abstract void SetString(string key, string value);
}
