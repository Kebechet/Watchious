namespace Watchious.Controls;

// Each is a style of the watch's own, from the largest to the smallest, which grows with the text size the user picked.
public enum TextStyle
{
    Body,
    Display,
    LargeTitle,
    Title,
    Headline,
    Caption,
    Footnote,

    // For numbers: all digits are equally wide, so a running one doesn't jump.
    LargeNumeral,
    Numeral,
    SmallNumeral,
}
