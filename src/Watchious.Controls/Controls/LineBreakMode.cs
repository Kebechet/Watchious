namespace Watchious.Controls;

// What happens to a text that is longer than a line, under MAUI's names.
public enum LineBreakMode
{
    // Goes on in the next line. After the last one there is room for, or MaxLines, it ends with "…".
    WordWrap,

    // One line: "…of the text".
    HeadTruncation,

    // One line, or MaxLines: "The start of…".
    TailTruncation,

    // One line: "The start…the text".
    MiddleTruncation,
}
