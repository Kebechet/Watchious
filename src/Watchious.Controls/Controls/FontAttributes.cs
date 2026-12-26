namespace Watchious.Controls;

/// <summary>Bold or italic letters, under MAUI's names. A TextStyle's own weight stays without Bold.</summary>
[Flags]
public enum FontAttributes
{
    /// <summary>As the TextStyle has it.</summary>
    None = 0,

    /// <summary>Bold letters.</summary>
    Bold = 1,

    /// <summary>Slanted letters.</summary>
    Italic = 2,
}
