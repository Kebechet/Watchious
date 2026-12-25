namespace Watchious.Controls;

// MAUI's FlowDirection, for a whole app (ITheme) or a page (IPage): which side the content starts from.
public enum FlowDirection
{
    // The theme's for a page, and for the theme that of the language in which the watch shows the app: right to left in Arabic, Hebrew or
    // Persian.
    MatchParent,

    LeftToRight,

    RightToLeft,
}
