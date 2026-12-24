using System.ComponentModel;
using Watchious.Controls;

namespace Watchious.Core.Tests.Pages;

// An app's own ITheme that changes all its colors at once.
public sealed class GoldenTheme : ITheme
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public Color? PageBackgroundColor => null;

    public Brush? PageBackground => null;

    public Color? Primary { get; private set; }

    public Color? OnPrimary { get; private set; }

    public Color? Surface { get; private set; }

    public Color? Error { get; private set; }

    public bool UseDynamicColor { get; private set; }

    public void Change(Color? primary = null, Color? onPrimary = null, Color? surface = null, Color? error = null, bool useDynamicColor = false)
    {
        Primary = primary;
        OnPrimary = onPrimary;
        Surface = surface;
        Error = error;
        UseDynamicColor = useDynamicColor;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }
}
