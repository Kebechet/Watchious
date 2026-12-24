using Kebechet.Types.Health.Enums;

namespace Watchious.Health;

// What a workout is for HealthKit. RawValue is HKWorkoutActivityType's
// (https://developer.apple.com/documentation/healthkit/hkworkoutactivitytype).
internal readonly record struct HealthKitActivityType(int RawValue, bool IsIndoor = false);

// The same pairs as Kebechet.Maui.Health's, so that a phone app reads the type that the watch recorded, except for a stationary
// bike and a frisbee: HealthKit has these as cycling indoors and as disc sports.
internal static class HealthKitActivityTypes
{
    // Without ActivityType.UnderwaterDiving, which watchOS 27 refuses as a workout session of an app.
    private static readonly Dictionary<ActivityType, HealthKitActivityType> Types = new()
    {
        [ActivityType.Unknown] = new(3000),
        [ActivityType.AmericanFootball] = new(1),
        [ActivityType.Archery] = new(2),
        [ActivityType.AustralianFootball] = new(3),
        [ActivityType.Badminton] = new(4),
        [ActivityType.Barre] = new(58),
        [ActivityType.Baseball] = new(5),
        [ActivityType.Basketball] = new(6),
        [ActivityType.Bowling] = new(7),
        [ActivityType.Boxing] = new(8),
        [ActivityType.Climbing] = new(9),
        [ActivityType.Cooldown] = new(80),
        [ActivityType.CoreTraining] = new(59),
        [ActivityType.Cricket] = new(10),
        [ActivityType.CrossTraining] = new(11),
        [ActivityType.Curling] = new(12),
        [ActivityType.Cycling] = new(13),
        [ActivityType.CyclingStationary] = new(13, IsIndoor: true),
        [ActivityType.Dance] = new(77),
        [ActivityType.DanceInspiredTraining] = new(15),
        [ActivityType.DiscSports] = new(75),
        [ActivityType.Elliptical] = new(16),
        [ActivityType.EquestrianSports] = new(17),
        [ActivityType.Fencing] = new(18),
        [ActivityType.Fishing] = new(19),
        [ActivityType.FitnessGaming] = new(76),
        [ActivityType.FrisbeeDisc] = new(75),
        [ActivityType.Golf] = new(21),
        [ActivityType.Gymnastics] = new(22),
        [ActivityType.Handball] = new(23),
        [ActivityType.HandCycling] = new(74),
        [ActivityType.HighIntensityIntervalTraining] = new(63),
        [ActivityType.Hiking] = new(24),
        [ActivityType.Hockey] = new(25),
        [ActivityType.Hunting] = new(26),
        [ActivityType.JumpRope] = new(64),
        [ActivityType.Kickboxing] = new(65),
        [ActivityType.Lacrosse] = new(27),
        [ActivityType.MartialArts] = new(28),
        [ActivityType.MindAndBody] = new(29),
        [ActivityType.MixedCardio] = new(73),
        [ActivityType.MixedMetabolicCardioTraining] = new(30),
        [ActivityType.PaddleSports] = new(31),
        [ActivityType.Pickleball] = new(79),
        [ActivityType.Pilates] = new(66),
        [ActivityType.Play] = new(32),
        [ActivityType.PreparationAndRecovery] = new(33),
        [ActivityType.Racquetball] = new(34),
        [ActivityType.Rowing] = new(35),
        [ActivityType.Rugby] = new(36),
        [ActivityType.Running] = new(37),
        [ActivityType.Sailing] = new(38),
        [ActivityType.SkatingSports] = new(39),
        [ActivityType.Skiing] = new(61),
        [ActivityType.Snowboarding] = new(67),
        [ActivityType.SnowSports] = new(40),
        [ActivityType.Soccer] = new(41),
        [ActivityType.Softball] = new(42),
        [ActivityType.Squash] = new(43),
        [ActivityType.StairClimbing] = new(44),
        [ActivityType.Stairs] = new(68),
        [ActivityType.StepTraining] = new(69),
        [ActivityType.StrengthTraining] = new(50),
        [ActivityType.Stretching] = new(62),
        [ActivityType.SurfingSports] = new(45),
        [ActivityType.SwimBikeRun] = new(82),
        [ActivityType.Swimming] = new(46),
        [ActivityType.TableTennis] = new(47),
        [ActivityType.TaiChi] = new(72),
        [ActivityType.Tennis] = new(48),
        [ActivityType.TrackAndField] = new(49),
        [ActivityType.Transition] = new(83),
        [ActivityType.Volleyball] = new(51),
        [ActivityType.Walking] = new(52),
        [ActivityType.WaterFitness] = new(53),
        [ActivityType.WaterPolo] = new(54),
        [ActivityType.WaterSports] = new(55),
        [ActivityType.Weightlifting] = new(20),
        [ActivityType.WheelchairRunPace] = new(71),
        [ActivityType.WheelchairWalkPace] = new(70),
        [ActivityType.Wrestling] = new(56),
        [ActivityType.Yoga] = new(57),
    };

    public static WorkoutCapabilities Capabilities { get; } = new(Types.Keys.ToDictionary(
        activityType => activityType,
        IReadOnlyCollection<WorkoutMetric> (_) => [WorkoutMetric.HeartRate, WorkoutMetric.EnergyBurned]));

    // Null for an activity that HealthKit has no type for.
    public static HealthKitActivityType? Find(ActivityType activityType)
    {
        return Types.TryGetValue(activityType, out var type) ? type : null;
    }
}
