namespace Watchious.Controls;

/// <summary>MAUI's FlowDirection, for a whole app (ITheme) or a page (IPage): which side the content starts from.</summary>
public enum FlowDirection
{
    /// <summary>
    /// The theme's for a page, and for the theme that of the language in which the watch shows the app: right to left in
    /// Arabic, Hebrew or Persian.
    /// </summary>
    MatchParent,

    /// <summary>As in English: the start is on the left.</summary>
    LeftToRight,

    /// <summary>As in Arabic and Hebrew: the start is on the right.</summary>
    RightToLeft,
}
