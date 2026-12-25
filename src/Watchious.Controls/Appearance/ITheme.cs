using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Watchious.Controls;

// The app's defaults, which the navigation reads for a page that has no value of its own, as MAUI's implicit page style
// does. WatchiousTheme is the built-in one; an app can register its own ITheme in the builder's Services instead.
public interface ITheme : INotifyPropertyChanged
{
    Color? PageBackgroundColor { get; }

    Brush? PageBackground { get; }

    // The app's accent color, which its controls show. Without one they have the platform's own colors, as with the next ones.
    Color? Primary { get; }

    // The text on Primary; without one, the one of black and white that can be read on it.
    Color? OnPrimary { get; }

    // What lies on the page and holds content: a List's rows on watchOS, a toggle or text field.
    Color? Surface { get; }

    Color? Error { get; }

    // On Wear OS 6 and newer, the colors of the watch face instead of the ones above, if the user's watch face has some.
    bool UseDynamicColor { get; }

    FlowDirection FlowDirection => FlowDirection.MatchParent;
}

// The built-in theme: builder.ConfigureTheme(theme => theme.PageBackgroundColor = ...) sets it up, and a page or service
// that injects it can change it while the app runs.
public sealed class WatchiousTheme : ITheme
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public Color? PageBackgroundColor
    {
        get;
        set => Set(ref field, value);
    }

    public Brush? PageBackground
    {
        get;
        set => Set(ref field, value);
    }

    public Color? Primary
    {
        get;
        set => SetColor(ref field, value);
    }

    public Color? OnPrimary
    {
        get;
        set => SetColor(ref field, value);
    }

    public Color? Surface
    {
        get;
        set => SetColor(ref field, value);
    }

    public Color? Error
    {
        get;
        set => SetColor(ref field, value);
    }

    public bool UseDynamicColor
    {
        get;
        set => Set(ref field, value);
    }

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
