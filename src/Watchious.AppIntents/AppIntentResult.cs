namespace Watchious.AppIntents;

/// <summary>How an IAppIntent ended.</summary>
/// <param name="Dialog">What Siri says and the watch shows, in the user's language. Null for nothing.</param>
public sealed record AppIntentResult(string? Dialog = null)
{
    /// <summary>
    /// The page that the app opens then, such as "/run". Only for an intent with OpensApp="true" in the project, as the others don't bring the
    /// app to the screen.
    /// </summary>
    public string? Route { get; init; }
}
