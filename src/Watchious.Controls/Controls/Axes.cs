namespace Watchious.Controls;

/// <summary>The directions in which a child of ViewThatFits has to fit.</summary>
[Flags]
public enum Axes
{
    /// <summary>From side to side.</summary>
    Horizontal = 1,

    /// <summary>From top to bottom.</summary>
    Vertical = 2,
}
