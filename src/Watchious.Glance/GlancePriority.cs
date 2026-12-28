namespace Watchious.Glance;

/// <summary>How a card compares with other apps' cards that are of use at the same time (GlanceRelevance.Between).</summary>
public enum GlancePriority
{
    /// <summary>As most cards.</summary>
    Normal,

    /// <summary>Before them: it is in the user's calendar, or they have to do something. RelevanceKit calls it scheduled.</summary>
    High,

    /// <summary>After them: it only tells the user something. RelevanceKit calls it informational.</summary>
    Low,
}
