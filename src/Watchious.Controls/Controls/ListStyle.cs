namespace Watchious.Controls;

/// <summary>How the rows of a List look while they scroll.</summary>
public enum ListStyle
{
    /// <summary>The platform's own: Elliptical on Wear OS, and what watchOS has for a List without a style.</summary>
    Automatic,

    /// <summary>The rows keep their size and look, wherever they are on the screen.</summary>
    Plain,

    /// <summary>
    /// The rows get smaller towards the top and bottom of the screen, as if they rolled off a rounded surface.
    /// </summary>
    Elliptical,

    /// <summary>
    /// Like Elliptical, but a row comes to rest in the middle of the screen. For a few large rows, each of which the user looks at.
    /// </summary>
    Carousel,
}
