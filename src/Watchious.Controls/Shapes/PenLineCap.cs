namespace Watchious.Controls.Shapes;

/// <summary>The end of a line, under MAUI's names.</summary>
public enum PenLineCap
{
    /// <summary>Ends at its last point.</summary>
    Flat,

    /// <summary>Goes on past it by half its width, with corners.</summary>
    Square,

    /// <summary>Goes on past it by half its width, as a half circle.</summary>
    Round,
}
