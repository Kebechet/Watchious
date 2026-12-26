namespace Watchious.Controls;

/// <summary>Where a ToolbarItem is on the page.</summary>
/// <remarks>A page has one item in each of the first three places. Each further one there is shown like Bottom.</remarks>
public enum ToolbarItemPlacement
{
    /// <summary>
    /// The page's main action, which Double Tap triggers on an Apple Watch and the one-handed gesture on Wear OS: in the middle
    /// of the bottom bar on watchOS, the edge button on Wear OS.
    /// </summary>
    Primary,

    /// <summary>
    /// The top left corner on watchOS, in place of the back button of an opened page. The time owns the top on Wear OS, which
    /// shows a row of buttons above the page's content.
    /// </summary>
    TopLeading,

    /// <summary>The top right corner on watchOS, and beside TopLeading on Wear OS.</summary>
    TopTrailing,

    /// <summary>Beside Primary in the bottom bar on watchOS, below the page's content on Wear OS.</summary>
    Bottom,
}
