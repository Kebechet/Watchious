namespace Watchious.Controls;

/// <summary>How the tabs of a TabView are arranged.</summary>
public enum TabViewStyle
{
    /// <summary>
    /// One above the other: the crown and a swipe turn them. A List or ScrollView in one scrolls to its end first.
    /// </summary>
    VerticalPage,

    /// <summary>Side by side: a swipe turns them.</summary>
    HorizontalPage,
}
