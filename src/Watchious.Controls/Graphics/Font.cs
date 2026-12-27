namespace Watchious.Controls.Graphics;

/// <summary>The font of a canvas's texts.</summary>
/// <param name="Name">A font of ConfigureFonts, or null for the watch's own.</param>
/// <param name="Weight">
/// From 100, the thinnest, to 900. 400 is a normal one and 700 a bold one. An Apple Watch has only the weight that is in the file of a font
/// of the app's own.
/// </param>
public readonly record struct Font(string? Name, int Weight = 400)
{
    /// <summary>The watch's own font.</summary>
    public static Font Default => new(null);

    /// <summary>The watch's own font in bold.</summary>
    public static Font DefaultBold => new(null, 700);
}
