namespace Watchious.Controls;

// How a control comes and goes when the page adds or removes it (@if, @foreach) or changes its IsVisible, while the ones beside it make
// room. In a List a row always comes and goes as the platform's own rows do, whichever of these it has.
[Flags]
public enum Transition
{
    None = 0,

    // It fades.
    Opacity = 1,

    // It grows from its middle, and shrinks to it.
    Scale = 2,

    // It comes in from where a line of text starts, and leaves to where the line ends.
    Slide = 4,
}
