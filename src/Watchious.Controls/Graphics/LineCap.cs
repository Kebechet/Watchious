namespace Watchious.Controls.Graphics;

/// <summary>How the ends of a canvas's line look.</summary>
public enum LineCap
{
    /// <summary>Cut off at its last point.</summary>
    Butt,

    /// <summary>A half circle around its last point.</summary>
    Round,

    /// <summary>Half the line's width longer than its last point.</summary>
    Square,
}
