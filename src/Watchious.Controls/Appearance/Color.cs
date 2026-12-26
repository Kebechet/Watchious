using System.Globalization;

namespace Watchious.Controls;

/// <summary>MAUI's Color: red, green, blue and alpha from 0 to 1, equal (also with ==) when their ARGB bytes are.</summary>
/// <remarks>
/// Color.FromArgb takes a hex string as MAUI's does: #RGB, #ARGB, #RRGGBB or #AARRGGBB, with or without the #.
/// </remarks>
public sealed record class Color
{
    /// <summary>Black.</summary>
    public Color()
    {
    }

    /// <summary>A gray, from 0 for black to 1 for white.</summary>
    /// <param name="gray">Red, green and blue in one.</param>
    public Color(float gray)
    {
        Red = Green = Blue = Component(gray);
    }

    /// <summary>An opaque color, each part from 0 to 1.</summary>
    /// <param name="red">From 0 to 1.</param>
    /// <param name="green">From 0 to 1.</param>
    /// <param name="blue">From 0 to 1.</param>
    public Color(float red, float green, float blue)
    {
        Red = Component(red);
        Green = Component(green);
        Blue = Component(blue);
    }

    /// <summary>A color, each part from 0 to 1.</summary>
    /// <param name="red">From 0 to 1.</param>
    /// <param name="green">From 0 to 1.</param>
    /// <param name="blue">From 0 to 1.</param>
    /// <param name="alpha">From 0, which can't be seen, to 1.</param>
    public Color(float red, float green, float blue, float alpha)
        : this(red, green, blue)
    {
        Alpha = Component(alpha);
    }

    /// <summary>An opaque color, each part from 0 to 255.</summary>
    /// <param name="red">From 0 to 255.</param>
    /// <param name="green">From 0 to 255.</param>
    /// <param name="blue">From 0 to 255.</param>
    public Color(byte red, byte green, byte blue)
        : this(red / 255f, green / 255f, blue / 255f)
    {
    }

    /// <summary>A color, each part from 0 to 255.</summary>
    /// <param name="red">From 0 to 255.</param>
    /// <param name="green">From 0 to 255.</param>
    /// <param name="blue">From 0 to 255.</param>
    /// <param name="alpha">From 0, which can't be seen, to 255.</param>
    public Color(byte red, byte green, byte blue, byte alpha)
        : this(red / 255f, green / 255f, blue / 255f, alpha / 255f)
    {
    }

    /// <summary>An opaque color, each part from 0 to 255.</summary>
    /// <param name="red">From 0 to 255.</param>
    /// <param name="green">From 0 to 255.</param>
    /// <param name="blue">From 0 to 255.</param>
    public Color(int red, int green, int blue)
        : this(red / 255f, green / 255f, blue / 255f)
    {
    }

    /// <summary>A color, each part from 0 to 255.</summary>
    /// <param name="red">From 0 to 255.</param>
    /// <param name="green">From 0 to 255.</param>
    /// <param name="blue">From 0 to 255.</param>
    /// <param name="alpha">From 0, which can't be seen, to 255.</param>
    public Color(int red, int green, int blue, int alpha)
        : this(red / 255f, green / 255f, blue / 255f, alpha / 255f)
    {
    }

    // One of ThemeColors, which the watch looks up in the theme.
    internal Color(string themeName)
    {
        ThemeName = themeName;
    }

    /// <summary>The red in the color, from 0 to 1.</summary>
    public float Red { get; }

    /// <summary>The green in the color, from 0 to 1.</summary>
    public float Green { get; }

    /// <summary>The blue in the color, from 0 to 1.</summary>
    public float Blue { get; }

    /// <summary>From 0, which can't be seen, to 1.</summary>
    public float Alpha { get; } = 1;

    internal string? ThemeName { get; }

    /// <summary>An opaque color, each part from 0 to 255.</summary>
    /// <param name="red">From 0 to 255.</param>
    /// <param name="green">From 0 to 255.</param>
    /// <param name="blue">From 0 to 255.</param>
    /// <returns>The color.</returns>
    public static Color FromRgb(int red, int green, int blue)
    {
        return new Color(red, green, blue);
    }

    /// <summary>A color, each part from 0 to 255.</summary>
    /// <param name="red">From 0 to 255.</param>
    /// <param name="green">From 0 to 255.</param>
    /// <param name="blue">From 0 to 255.</param>
    /// <param name="alpha">From 0, which can't be seen, to 255.</param>
    /// <returns>The color.</returns>
    public static Color FromRgba(int red, int green, int blue, int alpha)
    {
        return new Color(red, green, blue, alpha);
    }

    /// <summary>An opaque color, each part from 0 to 1.</summary>
    /// <param name="red">From 0 to 1.</param>
    /// <param name="green">From 0 to 1.</param>
    /// <param name="blue">From 0 to 1.</param>
    /// <returns>The color.</returns>
    public static Color FromRgb(double red, double green, double blue)
    {
        return new Color((float)red, (float)green, (float)blue);
    }

    /// <summary>A color, each part from 0 to 1.</summary>
    /// <param name="red">From 0 to 1.</param>
    /// <param name="green">From 0 to 1.</param>
    /// <param name="blue">From 0 to 1.</param>
    /// <param name="alpha">From 0, which can't be seen, to 1.</param>
    /// <returns>The color.</returns>
    public static Color FromRgba(double red, double green, double blue, double alpha)
    {
        return new Color((float)red, (float)green, (float)blue, (float)alpha);
    }

    /// <summary>The color of a number such as 0xFFFF6347: alpha, red, green and blue, a byte each.</summary>
    /// <param name="argb">The four bytes.</param>
    /// <returns>The color.</returns>
    public static Color FromUint(uint argb)
    {
        return new Color((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb, (byte)(argb >> 24));
    }

    /// <summary>The color of a text such as "#FF6347".</summary>
    /// <param name="hex">#RGB, #ARGB, #RRGGBB or #AARRGGBB, with or without the #.</param>
    /// <returns>The color.</returns>
    /// <exception cref="FormatException">The text is none of these.</exception>
    public static Color FromArgb(string hex)
    {
        ArgumentNullException.ThrowIfNull(hex);
        var digits = hex.StartsWith('#') ? hex[1..] : hex;
        if (!digits.All(char.IsAsciiHexDigit))
        {
            throw new FormatException($"'{hex}' is not a color: use #RGB, #ARGB, #RRGGBB or #AARRGGBB.");
        }

        return digits.Length switch
        {
            3 => FromRgba(Nibble(digits[0]), Nibble(digits[1]), Nibble(digits[2]), 255),
            4 => FromRgba(Nibble(digits[1]), Nibble(digits[2]), Nibble(digits[3]), Nibble(digits[0])),
            6 => FromRgba(Byte(digits, 0), Byte(digits, 2), Byte(digits, 4), 255),
            8 => FromRgba(Byte(digits, 2), Byte(digits, 4), Byte(digits, 6), Byte(digits, 0)),
            _ => throw new FormatException($"'{hex}' is not a color: use #RGB, #ARGB, #RRGGBB or #AARRGGBB."),
        };
    }

    /// <summary>As MAUI's: #AARRGGBB when asked for the alpha or when the color isn't opaque, #RRGGBB otherwise.</summary>
    public string ToArgbHex(bool includeAlpha = false)
    {
        return includeAlpha || Alpha < 1
            ? $"#{ToByte(Alpha):X2}{ToByte(Red):X2}{ToByte(Green):X2}{ToByte(Blue):X2}"
            : $"#{ToByte(Red):X2}{ToByte(Green):X2}{ToByte(Blue):X2}";
    }

    /// <summary>#RRGGBBAA when asked for the alpha or when the color isn't opaque, #RRGGBB otherwise.</summary>
    /// <param name="includeAlpha">Whether an opaque color gets its FF too.</param>
    /// <returns>The text.</returns>
    public string ToRgbaHex(bool includeAlpha = false)
    {
        return includeAlpha || Alpha < 1
            ? $"#{ToByte(Red):X2}{ToByte(Green):X2}{ToByte(Blue):X2}{ToByte(Alpha):X2}"
            : $"#{ToByte(Red):X2}{ToByte(Green):X2}{ToByte(Blue):X2}";
    }

    /// <summary>Whether the other is the same color, by the bytes of alpha, red, green and blue.</summary>
    /// <param name="other">The color to compare with.</param>
    /// <returns>True for the same color.</returns>
    public bool Equals(Color? other)
    {
        return other is not null && ThemeName == other.ThemeName && ToArgb() == other.ToArgb();
    }

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return HashCode.Combine(ThemeName, ToArgb());
    }

    /// <inheritdoc />
    public override string ToString()
    {
        if (ThemeName is not null)
        {
            return $"[Color: {nameof(ThemeColors)}.{ThemeName}]";
        }

        return string.Create(CultureInfo.InvariantCulture, $"[Color: Red={Red}, Green={Green}, Blue={Blue}, Alpha={Alpha}]");
    }

    // #RRGGBBAA, the order CSS and the hosts read, or the name of a theme color.
    internal string ToProtocol()
    {
        return ThemeName ?? ToRgbaHex(includeAlpha: true);
    }

    private int ToArgb()
    {
        return (ToByte(Alpha) << 24) | (ToByte(Red) << 16) | (ToByte(Green) << 8) | ToByte(Blue);
    }

    // NaN, which Math.Clamp keeps, would reach the hosts as an invalid color.
    private static float Component(float value)
    {
        return float.IsNaN(value) ? 0 : Math.Clamp(value, 0, 1);
    }

    private static int Nibble(char digit)
    {
        return int.Parse(new string(digit, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
    }

    private static int Byte(string digits, int start)
    {
        return int.Parse(digits.AsSpan(start, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
    }

    private static int ToByte(float component)
    {
        return (int)MathF.Round(component * 255);
    }
}
