namespace Watchious.Glance;

/// <summary>A button of a card, which opens a page of the app.</summary>
/// <remarks>With an icon the button may show only that. A screen reader says the text.</remarks>
/// <param name="Text">What the button does, in a word or two.</param>
/// <param name="Route">The page that it opens, such as /walk.</param>
public sealed record GlanceButton(string Text, string Route) : GlanceElement;
