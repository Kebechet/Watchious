namespace Watchious.Controls;

/// <summary>
/// The size and weight of a text. Each is a style of the watch's own, from the largest to the smallest, which grows with the
/// text size the user picked.
/// </summary>
public enum TextStyle
{
    /// <summary>body on watchOS, bodyMedium on Wear OS. The default.</summary>
    Body,

    /// <summary>largeTitle on watchOS, displayLarge on Wear OS.</summary>
    Display,

    /// <summary>title2 on watchOS, displayMedium on Wear OS.</summary>
    LargeTitle,

    /// <summary>title3 on watchOS, titleMedium on Wear OS.</summary>
    Title,

    /// <summary>headline on watchOS, titleSmall on Wear OS.</summary>
    Headline,

    /// <summary>caption on watchOS, bodySmall on Wear OS.</summary>
    Caption,

    /// <summary>footnote on watchOS, bodyExtraSmall on Wear OS.</summary>
    Footnote,

    /// <summary>50 points on watchOS, numeralLarge on Wear OS.</summary>
    /// <remarks>For numbers: all digits are equally wide, so a running one doesn't jump.</remarks>
    LargeNumeral,

    /// <summary>largeTitle on watchOS, numeralMedium on Wear OS.</summary>
    Numeral,

    /// <summary>title2 on watchOS, numeralSmall on Wear OS.</summary>
    SmallNumeral,
}
