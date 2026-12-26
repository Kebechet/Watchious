namespace Watchious.Controls;

/// <summary>
/// How a control comes and goes when the page adds or removes it (@if, @foreach) or changes its IsVisible, while the ones
/// beside it make room.
/// </summary>
/// <remarks>
/// In a List a row always comes and goes as the platform's own rows do, whichever of these it has.
/// </remarks>
[Flags]
public enum Transition
{
    /// <summary>The control is there, or gone, at once.</summary>
    None = 0,

    /// <summary>It fades.</summary>
    Opacity = 1,

    /// <summary>It grows from its middle, and shrinks to it.</summary>
    Scale = 2,

    /// <summary>It comes in from where a line of text starts, and leaves to where the line ends.</summary>
    Slide = 4,
}
