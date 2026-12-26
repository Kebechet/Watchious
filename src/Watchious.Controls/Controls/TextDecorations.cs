namespace Watchious.Controls;

/// <summary>Lines under or through a text, under MAUI's names.</summary>
[Flags]
public enum TextDecorations
{
    /// <summary>No line.</summary>
    None = 0,

    /// <summary>A line under the text.</summary>
    Underline = 1,

    /// <summary>A line through the text.</summary>
    Strikethrough = 2,
}
