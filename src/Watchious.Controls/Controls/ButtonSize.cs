namespace Watchious.Controls;

/// <summary>How large a button is.</summary>
public enum ButtonSize
{
    /// <summary>The watch's own size for a button.</summary>
    Automatic,

    /// <summary>
    /// Lower, and only as wide as its content on Wear OS. For what isn't often needed, as it is harder to hit.
    /// </summary>
    Compact,
}
