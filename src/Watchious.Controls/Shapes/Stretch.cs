namespace Watchious.Controls.Shapes;

/// <summary>How a Path gets into the size of its control, under MAUI's names.</summary>
public enum Stretch
{
    /// <summary>It isn't scaled: its points are where its Data says, from the control's top left.</summary>
    None,

    /// <summary>It fills the control, also when that changes its proportions.</summary>
    Fill,

    /// <summary>It is as large as fits into the control.</summary>
    Uniform,

    /// <summary>It is as large as it takes to cover the control. What doesn't fit is cut off.</summary>
    UniformToFill,
}
