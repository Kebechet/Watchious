using Kebechet.Types.Health.Enums;

namespace Watchious.Health;

// What a workout is for HealthKit. RawValue is HKWorkoutActivityType's
// (https://developer.apple.com/documentation/healthkit/hkworkoutactivitytype). Distance is the one that HealthKit collects during
// it, as HKLiveWorkoutDataSource.typesToCollect says on watchOS 27: more than one only for a workout with several sports.
internal readonly record struct HealthKitActivityType(int RawValue, HealthKitTypes Distance = HealthKitTypes.None, bool IsIndoor = false);

// The bits that watchious_health_request_authorization takes.
[Flags]
internal enum HealthKitTypes
{
    None = 0,
    HeartRate = 1,
    ActiveEnergy = 1 << 1,
    Steps = 1 << 2,
    Workouts = 1 << 3,
    DistanceWalkingRunning = 1 << 4,
    DistanceCycling = 1 << 5,
    DistanceSwimming = 1 << 6,
    DistanceWheelchair = 1 << 7,
    DistanceDownhillSnowSports = 1 << 8,
    DistanceCrossCountrySkiing = 1 << 9,
    DistancePaddleSports = 1 << 10,
    DistanceRowing = 1 << 11,
    DistanceSkatingSports = 1 << 12,
    FlightsClimbed = 1 << 13,
}

// The same pairs as Kebechet.Maui.Health's, so that a phone app reads the type that the watch recorded, except for a stationary
// bike and a frisbee: HealthKit has these as cycling indoors and as disc sports.
internal static class HealthKitActivityTypes
{
    // Without ActivityType.UnderwaterDiving, which watchOS 27 refuses as a workout session of an app.
    private static readonly Dictionary<ActivityType, HealthKitActivityType> Types = new()
    {
        [ActivityType.Unknown] = new(3000),
        [ActivityType.AmericanFootball] = new(1, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Archery] = new(2),
        [ActivityType.AustralianFootball] = new(3, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Badminton] = new(4, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Barre] = new(58),
        [ActivityType.Baseball] = new(5, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Basketball] = new(6, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Bowling] = new(7, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Boxing] = new(8, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Climbing] = new(9),
        [ActivityType.Cooldown] = new(80),
        [ActivityType.CoreTraining] = new(59),
        [ActivityType.Cricket] = new(10, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.CrossTraining] = new(11, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Curling] = new(12),
        [ActivityType.Cycling] = new(13, HealthKitTypes.DistanceCycling),
        [ActivityType.CyclingStationary] = new(13, HealthKitTypes.DistanceCycling, IsIndoor: true),
        [ActivityType.Dance] = new(77),
        [ActivityType.DanceInspiredTraining] = new(15),
        [ActivityType.DiscSports] = new(75, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Elliptical] = new(16),
        [ActivityType.EquestrianSports] = new(17),
        [ActivityType.Fencing] = new(18, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Fishing] = new(19),
        [ActivityType.FitnessGaming] = new(76),
        [ActivityType.FrisbeeDisc] = new(75, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Golf] = new(21, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Gymnastics] = new(22),
        [ActivityType.Handball] = new(23, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.HandCycling] = new(74),
        [ActivityType.HighIntensityIntervalTraining] = new(63),
        [ActivityType.Hiking] = new(24, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Hockey] = new(25, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Hunting] = new(26, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.JumpRope] = new(64, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Kickboxing] = new(65),
        [ActivityType.Lacrosse] = new(27, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.MartialArts] = new(28),
        [ActivityType.MindAndBody] = new(29),
        [ActivityType.MixedCardio] = new(73, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.MixedMetabolicCardioTraining] = new(30, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.PaddleSports] = new(31, HealthKitTypes.DistancePaddleSports),
        [ActivityType.Pickleball] = new(79),
        [ActivityType.Pilates] = new(66),
        [ActivityType.Play] = new(32, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.PreparationAndRecovery] = new(33),
        [ActivityType.Racquetball] = new(34, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Rowing] = new(35, HealthKitTypes.DistanceRowing),
        [ActivityType.Rugby] = new(36, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Running] = new(37, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Sailing] = new(38),
        [ActivityType.SkatingSports] = new(39, HealthKitTypes.DistanceSkatingSports),
        [ActivityType.Skiing] = new(61, HealthKitTypes.DistanceDownhillSnowSports),
        [ActivityType.Snowboarding] = new(67, HealthKitTypes.DistanceDownhillSnowSports),
        [ActivityType.SnowSports] = new(40),
        [ActivityType.Soccer] = new(41, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Softball] = new(42, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Squash] = new(43, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.StairClimbing] = new(44),
        [ActivityType.Stairs] = new(68),
        [ActivityType.StepTraining] = new(69),
        [ActivityType.StrengthTraining] = new(50),
        [ActivityType.Stretching] = new(62),
        [ActivityType.SurfingSports] = new(45),
        [ActivityType.SwimBikeRun] = new(82, HealthKitTypes.DistanceWalkingRunning | HealthKitTypes.DistanceCycling | HealthKitTypes.DistanceSwimming),
        [ActivityType.Swimming] = new(46, HealthKitTypes.DistanceSwimming),
        [ActivityType.TableTennis] = new(47, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.TaiChi] = new(72),
        [ActivityType.Tennis] = new(48, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.TrackAndField] = new(49, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Transition] = new(83),
        [ActivityType.Volleyball] = new(51, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.Walking] = new(52, HealthKitTypes.DistanceWalkingRunning),
        [ActivityType.WaterFitness] = new(53),
        [ActivityType.WaterPolo] = new(54),
        [ActivityType.WaterSports] = new(55),
        [ActivityType.Weightlifting] = new(20),
        [ActivityType.WheelchairRunPace] = new(71, HealthKitTypes.DistanceWheelchair),
        [ActivityType.WheelchairWalkPace] = new(70, HealthKitTypes.DistanceWheelchair),
        [ActivityType.Wrestling] = new(56),
        [ActivityType.Yoga] = new(57),
    };

    public static WorkoutCapabilities Capabilities { get; } = new(Types.ToDictionary(
        type => type.Key,
        IReadOnlyCollection<WorkoutMetric> (type) => [.. GetMetrics(type.Value)]));

    // What the workouts of these types measure, or those of all when it is null.
    public static HealthKitTypes GetMeasured(IReadOnlyCollection<ActivityType>? activityTypes)
    {
        return Types
            .Where(type => activityTypes?.Contains(type.Key) ?? true)
            .Aggregate(HealthKitTypes.HeartRate | HealthKitTypes.ActiveEnergy, (types, type) => types | type.Value.Distance);
    }

    private static IEnumerable<WorkoutMetric> GetMetrics(HealthKitActivityType type)
    {
        yield return WorkoutMetric.HeartRate;
        yield return WorkoutMetric.EnergyBurned;
        if (type.Distance != HealthKitTypes.None)
        {
            yield return WorkoutMetric.Distance;
        }

        // The positions are Core Location's, whatever the activity is.
        if (!type.IsIndoor)
        {
            yield return WorkoutMetric.Route;
        }
    }

    // Null for an activity that HealthKit has no type for.
    public static HealthKitActivityType? Find(ActivityType activityType)
    {
        return Types.TryGetValue(activityType, out var type) ? type : null;
    }

    // Of two with the same number, the first one, unless the place tells them apart. Unknown for one that this version doesn't know.
    public static ActivityType ToActivityType(int rawValue, bool isIndoor)
    {
        var types = Types.Where(type => type.Value.RawValue == rawValue).ToList();
        return types.Where(type => type.Value.IsIndoor == isIndoor).Concat(types).Select(type => type.Key).FirstOrDefault(ActivityType.Unknown);
    }
}
