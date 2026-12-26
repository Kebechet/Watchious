using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Watchious.Controls;

/// <summary>
/// The app's defaults, which the navigation reads for a page that has no value of its own, as MAUI's implicit page style does.
/// </summary>
/// <remarks>
/// WatchiousTheme is the built-in one; an app can register its own ITheme in the builder's Services instead.
/// </remarks>
public interface ITheme : INotifyPropertyChanged
{
    /// <summary>The color behind each page that sets none itself.</summary>
    Color? PageBackgroundColor { get; }

    /// <summary>What is behind each page that sets nothing itself, such as a gradient. Wins over PageBackgroundColor.</summary>
    Brush? PageBackground { get; }

    /// <summary>
    /// The app's accent color, which its controls show. Without one they have the platform's own colors, as with the next ones.
    /// </summary>
    Color? Primary { get; }

    /// <summary>The text on Primary; without one, the one of black and white that can be read on it.</summary>
    Color? OnPrimary { get; }

    /// <summary>What lies on the page and holds content: a List's rows on watchOS, a toggle or text field.</summary>
    Color? Surface { get; }

    /// <summary>The color of a destructive button, and of what a page draws in ThemeColors.Error.</summary>
    Color? Error { get; }

    /// <summary>
    /// On Wear OS 6 and newer, the colors of the watch face instead of the ones above, if the user's watch face has some.
    /// </summary>
    bool UseDynamicColor { get; }

    /// <summary>
    /// Which side the content of the app starts from. By default as in the language in which the watch shows the app.
    /// </summary>
    FlowDirection FlowDirection => FlowDirection.MatchParent;
}

/// <summary>
/// The built-in theme: builder.ConfigureTheme(theme =&gt; theme.PageBackgroundColor = ...) sets it up, and a page or service
/// that injects it can change it while the app runs.
/// </summary>
public sealed class WatchiousTheme : ITheme
{
    /// <summary>One of the theme's values has changed. The app takes it over at once.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The color behind each page that sets none itself.</summary>
    public Color? PageBackgroundColor
    {
        get;
        set => Set(ref field, value);
    }

    /// <summary>What is behind each page that sets nothing itself, such as a gradient. Wins over PageBackgroundColor.</summary>
    public Brush? PageBackground
    {
        get;
        set => Set(ref field, value);
    }

    /// <inheritdoc />
    public Color? Primary
    {
        get;
        set => SetColor(ref field, value);
    }

    /// <inheritdoc />
    public Color? OnPrimary
    {
        get;
        set => SetColor(ref field, value);
    }

    /// <inheritdoc />
    public Color? Surface
    {
        get;
        set => SetColor(ref field, value);
    }

    /// <inheritdoc />
    public Color? Error
    {
        get;
        set => SetColor(ref field, value);
    }

    /// <inheritdoc />
    public bool UseDynamicColor
    {
        get;
        set => Set(ref field, value);
    }

    /// <inheritdoc />
    public FlowDirection FlowDirection
    {
        get;
        set => Set(ref field, value);
    }

    private void SetColor(ref Color? field, Color? value, [CallerMemberName] string? propertyName = null)
    {
        if (value?.ThemeName is not null)
        {
            throw new ArgumentException($"The theme's {propertyName} can't be {value}: the theme says what ThemeColors are.", nameof(value));
        }

        Set(ref field, value, propertyName);
    }

    private void Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
