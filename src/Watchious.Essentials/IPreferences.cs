using System.Diagnostics.CodeAnalysis;

namespace Watchious.Essentials;

/// <summary>
/// Small values kept between launches: SharedPreferences on Wear OS, UserDefaults on watchOS, like MAUI's Preferences.
/// </summary>
public interface IPreferences
{
    /// <summary>Whether there is a value.</summary>
    /// <param name="key">The value's name.</param>
    /// <returns>True when there is one.</returns>
    bool ContainsKey(string key);

    /// <summary>Deletes a value. Does nothing when there is none.</summary>
    /// <param name="key">The value's name.</param>
    void Remove(string key);

    /// <summary>Deletes all values that the app kept here.</summary>
    void Clear();

    /// <summary>Reads a text.</summary>
    /// <param name="key">The value's name.</param>
    /// <param name="defaultValue">What to return without a value.</param>
    /// <returns>The value. Null only when the default is null.</returns>
    [return: NotNullIfNotNull(nameof(defaultValue))]
    string? Get(string key, string? defaultValue);

    /// <summary>Reads a true or false.</summary>
    /// <param name="key">The value's name.</param>
    /// <param name="defaultValue">What to return without a value.</param>
    /// <returns>The value.</returns>
    bool Get(string key, bool defaultValue);

    /// <summary>Reads a whole number.</summary>
    /// <param name="key">The value's name.</param>
    /// <param name="defaultValue">What to return without a value.</param>
    /// <returns>The value.</returns>
    int Get(string key, int defaultValue);

    /// <summary>Reads a whole number.</summary>
    /// <param name="key">The value's name.</param>
    /// <param name="defaultValue">What to return without a value.</param>
    /// <returns>The value.</returns>
    long Get(string key, long defaultValue);

    /// <summary>Reads a number.</summary>
    /// <param name="key">The value's name.</param>
    /// <param name="defaultValue">What to return without a value.</param>
    /// <returns>The value.</returns>
    double Get(string key, double defaultValue);

    /// <summary>Keeps a text. Null deletes the value, as in MAUI.</summary>
    /// <param name="key">The value's name.</param>
    /// <param name="value">The value.</param>
    void Set(string key, string? value);

    /// <summary>Keeps a true or false.</summary>
    /// <param name="key">The value's name.</param>
    /// <param name="value">The value.</param>
    void Set(string key, bool value);

    /// <summary>Keeps a whole number.</summary>
    /// <param name="key">The value's name.</param>
    /// <param name="value">The value.</param>
    void Set(string key, int value);

    /// <summary>Keeps a whole number.</summary>
    /// <param name="key">The value's name.</param>
    /// <param name="value">The value.</param>
    void Set(string key, long value);

    /// <summary>Keeps a number.</summary>
    /// <param name="key">The value's name.</param>
    /// <param name="value">The value.</param>
    void Set(string key, double value);
}
