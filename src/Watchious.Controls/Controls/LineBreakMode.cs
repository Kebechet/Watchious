namespace Watchious.Controls;

/// <summary>What happens to a text that is longer than a line, under MAUI's names.</summary>
public enum LineBreakMode
{
    /// <summary>Goes on in the next line. After the last one there is room for, or MaxLines, it ends with "…".</summary>
    WordWrap,

    /// <summary>One line: "…of the text".</summary>
    HeadTruncation,

    /// <summary>One line, or MaxLines: "The start of…".</summary>
    TailTruncation,

    /// <summary>One line: "The start…the text".</summary>
    MiddleTruncation,
}
