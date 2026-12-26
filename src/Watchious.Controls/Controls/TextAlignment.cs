namespace Watchious.Controls;

/// <summary>Where the lines of a text are, under MAUI's names.</summary>
/// <remarks>Start and End are left and right, and the other way round where text runs from right to left.</remarks>
public enum TextAlignment
{
    /// <summary>On the left, or on the right in a right-to-left layout.</summary>
    Start,

    /// <summary>In the middle.</summary>
    Center,

    /// <summary>On the right, or on the left in a right-to-left layout.</summary>
    End,
}
