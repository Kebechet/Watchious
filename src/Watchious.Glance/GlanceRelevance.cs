using Watchious.Essentials;

namespace Watchious.Glance;

/// <summary>A time, a place or a situation in which a card is of use (GlanceCard.RelevantWhen).</summary>
/// <remarks>
/// An Apple Watch then moves the card up in its Smart Stack, and may show it there although the user hasn't added it. The watch decides that
/// by itself, and the app doesn't hear of it. These are the RelevantContext values of Apple's RelevanceKit.
/// <code>
/// RelevantWhen =
/// [
///     GlanceRelevance.Between(departure.AddMinutes(-20), departure, GlancePriority.High),
///     GlanceRelevance.AtWork,
/// ],
/// </code>
/// </remarks>
public sealed record GlanceRelevance
{
    private GlanceRelevance(string kind)
    {
        Kind = kind;
    }

    /// <summary>At the user's home, as the watch has learned it. The app needs the location's permission.</summary>
    public static GlanceRelevance AtHome { get; } = new("home");

    /// <summary>At the user's work, as the watch has learned it. The app needs the location's permission.</summary>
    public static GlanceRelevance AtWork { get; } = new("work");

    /// <summary>At the user's school, as the watch has learned it. The app needs the location's permission.</summary>
    public static GlanceRelevance AtSchool { get; } = new("school");

    /// <summary>On the way to work or back, as the watch has learned it. The app needs the location's permission.</summary>
    public static GlanceRelevance DuringCommute { get; } = new("commute");

    /// <summary>When the user usually wakes up. The user has to allow the app to read their sleep from Health.</summary>
    public static GlanceRelevance AtWakeUp { get; } = new("wakeUp");

    /// <summary>When the user usually goes to bed. The user has to allow the app to read their sleep from Health.</summary>
    public static GlanceRelevance AtBedtime { get; } = new("bedtime");

    /// <summary>During a workout. The user has to allow the app to read their workouts from Health.</summary>
    public static GlanceRelevance DuringWorkout { get; } = new("workout");

    /// <summary>While headphones are connected to the watch.</summary>
    public static GlanceRelevance WithHeadphones { get; } = new("headphones");

    internal string Kind { get; }

    internal DateTimeOffset? Start { get; private init; }

    internal DateTimeOffset? End { get; private init; }

    internal GlancePriority Priority { get; private init; }

    internal double? Latitude { get; private init; }

    internal double? Longitude { get; private init; }

    internal double? Meters { get; private init; }

    /// <summary>Between two moments, such as the last 20 minutes before a bus leaves.</summary>
    /// <param name="start">The first moment.</param>
    /// <param name="end">The last one.</param>
    /// <param name="priority">How it compares with other apps' cards of the same time.</param>
    /// <returns>The time.</returns>
    /// <exception cref="ArgumentOutOfRangeException">It ends before it starts.</exception>
    public static GlanceRelevance Between(DateTimeOffset start, DateTimeOffset end, GlancePriority priority = GlancePriority.Normal)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(end, start);
        return new GlanceRelevance("time") { Start = start, End = end, Priority = priority };
    }

    /// <summary>Near a place, such as the user's favorite shop. The app needs the location's permission.</summary>
    /// <param name="location">The place.</param>
    /// <param name="meters">How far from it the card is still of use.</param>
    /// <returns>The place.</returns>
    /// <exception cref="ArgumentOutOfRangeException">It isn't on the Earth, or the distance isn't above 0.</exception>
    public static GlanceRelevance Near(Location location, double meters)
    {
        Check(location.Latitude, 90);
        Check(location.Longitude, 180);
        if (!double.IsFinite(meters) || meters <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(meters), meters, "The distance has to be above 0.");
        }

        return new GlanceRelevance("place") { Latitude = location.Latitude, Longitude = location.Longitude, Meters = meters };

        static void Check(double degrees, double most)
        {
            // Not a number is neither.
            if (!(Math.Abs(degrees) <= most))
            {
                throw new ArgumentOutOfRangeException(nameof(location), degrees, "The place isn't on the Earth.");
            }
        }
    }
}
