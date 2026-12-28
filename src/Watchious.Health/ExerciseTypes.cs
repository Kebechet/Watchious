using Kebechet.Types.Health.Enums;

namespace Watchious.Health;

// Health Services' androidx.health.services.client.data.ExerciseType by its id, without the strength exercises such as squats,
// which ActivityType doesn't tell apart.
internal enum ExerciseType
{
    Badminton = 2,
    Baseball = 4,
    Basketball = 5,
    Biking = 8,
    BikingStationary = 9,
    BootCamp = 10,
    Boxing = 11,
    Calisthenics = 13,
    Cricket = 14,
    Dancing = 16,
    Elliptical = 25,
    ExerciseClass = 26,
    Fencing = 27,
    FrisbeeDisc = 28,
    FootballAmerican = 29,
    FootballAustralian = 30,
    Golf = 32,
    GuidedBreathing = 33,
    Gymnastics = 34,
    Handball = 35,
    HighIntensityIntervalTraining = 36,
    Hiking = 37,
    IceHockey = 38,
    IceSkating = 39,
    JumpRope = 40,
    MartialArts = 44,
    Meditation = 45,
    Paddling = 46,
    ParaGliding = 47,
    Pilates = 48,
    Racquetball = 50,
    RockClimbing = 51,
    RollerHockey = 52,
    Rowing = 53,
    RowingMachine = 54,
    Running = 55,
    RunningTreadmill = 56,
    Rugby = 57,
    Sailing = 58,
    ScubaDiving = 59,
    Skating = 60,
    Skiing = 61,
    Snowboarding = 62,
    Snowshoeing = 63,
    Soccer = 64,
    Softball = 65,
    Squash = 66,
    StairClimbing = 68,
    StairClimbingMachine = 69,
    StrengthTraining = 70,
    Stretching = 71,
    Surfing = 72,
    SwimmingOpenWater = 73,
    SwimmingPool = 74,
    TableTennis = 75,
    Tennis = 76,
    Volleyball = 78,
    Walking = 79,
    WaterPolo = 80,
    Weightlifting = 81,
    Workout = 82,
    Yoga = 83,
    InlineSkating = 87,
    HorseRiding = 88,
    RollerSkating = 89,
    CrossCountrySkiing = 91,
    AlpineSkiing = 92,
}

// What the watch measures during an exercise, and whether it can pause it by itself.
internal sealed record WatchExercise(IReadOnlyCollection<WorkoutMetric> Metrics, bool CanPauseAutomatically = false);

// What a workout is for Health Services: the first of an activity's exercise types that the watch has. The same pairs as
// Kebechet.Maui.Health's for Health Connect, so that a phone app reads the type that the watch recorded.
internal static class ExerciseTypes
{
    private static readonly Dictionary<ActivityType, ExerciseType[]> Candidates = new()
    {
        [ActivityType.Unknown] = [ExerciseType.Workout],
        [ActivityType.AmericanFootball] = [ExerciseType.FootballAmerican],
        [ActivityType.AustralianFootball] = [ExerciseType.FootballAustralian],
        [ActivityType.Badminton] = [ExerciseType.Badminton],
        [ActivityType.Baseball] = [ExerciseType.Baseball],
        [ActivityType.Basketball] = [ExerciseType.Basketball],
        [ActivityType.BootCamp] = [ExerciseType.BootCamp],
        [ActivityType.Boxing] = [ExerciseType.Boxing],
        [ActivityType.Calisthenics] = [ExerciseType.Calisthenics],
        [ActivityType.Climbing] = [ExerciseType.RockClimbing],
        [ActivityType.Cricket] = [ExerciseType.Cricket],
        [ActivityType.Cycling] = [ExerciseType.Biking],
        [ActivityType.CyclingStationary] = [ExerciseType.BikingStationary],
        [ActivityType.Dance] = [ExerciseType.Dancing],
        [ActivityType.DiscSports] = [ExerciseType.FrisbeeDisc],
        [ActivityType.Elliptical] = [ExerciseType.Elliptical],
        [ActivityType.ExerciseClass] = [ExerciseType.ExerciseClass],
        [ActivityType.EquestrianSports] = [ExerciseType.HorseRiding],
        [ActivityType.Fencing] = [ExerciseType.Fencing],
        [ActivityType.FrisbeeDisc] = [ExerciseType.FrisbeeDisc],
        [ActivityType.Golf] = [ExerciseType.Golf],
        [ActivityType.Gymnastics] = [ExerciseType.Gymnastics],
        [ActivityType.Handball] = [ExerciseType.Handball],
        [ActivityType.HighIntensityIntervalTraining] = [ExerciseType.HighIntensityIntervalTraining],
        [ActivityType.Hiking] = [ExerciseType.Hiking],
        [ActivityType.Hockey] = [ExerciseType.IceHockey, ExerciseType.RollerHockey],
        [ActivityType.JumpRope] = [ExerciseType.JumpRope],
        [ActivityType.MartialArts] = [ExerciseType.MartialArts],
        [ActivityType.MindAndBody] = [ExerciseType.GuidedBreathing, ExerciseType.Meditation],
        [ActivityType.PaddleSports] = [ExerciseType.Paddling],
        [ActivityType.Paragliding] = [ExerciseType.ParaGliding],
        [ActivityType.Pilates] = [ExerciseType.Pilates],
        [ActivityType.Racquetball] = [ExerciseType.Racquetball],
        [ActivityType.Rowing] = [ExerciseType.Rowing, ExerciseType.RowingMachine],
        [ActivityType.Rugby] = [ExerciseType.Rugby],
        [ActivityType.Running] = [ExerciseType.Running],
        [ActivityType.Sailing] = [ExerciseType.Sailing],
        [ActivityType.SkatingSports] = [ExerciseType.Skating, ExerciseType.IceSkating, ExerciseType.InlineSkating, ExerciseType.RollerSkating],
        [ActivityType.Skiing] = [ExerciseType.Skiing, ExerciseType.AlpineSkiing, ExerciseType.CrossCountrySkiing],
        [ActivityType.Snowboarding] = [ExerciseType.Snowboarding],
        [ActivityType.SnowSports] = [ExerciseType.Snowshoeing],
        [ActivityType.Soccer] = [ExerciseType.Soccer],
        [ActivityType.Softball] = [ExerciseType.Softball],
        [ActivityType.Squash] = [ExerciseType.Squash],
        [ActivityType.StairClimbing] = [ExerciseType.StairClimbing, ExerciseType.StairClimbingMachine],
        [ActivityType.Stairs] = [ExerciseType.StairClimbing],
        [ActivityType.StrengthTraining] = [ExerciseType.StrengthTraining, ExerciseType.Weightlifting],
        [ActivityType.Stretching] = [ExerciseType.Stretching],
        [ActivityType.SurfingSports] = [ExerciseType.Surfing],
        [ActivityType.Swimming] = [ExerciseType.SwimmingPool, ExerciseType.SwimmingOpenWater],
        [ActivityType.TableTennis] = [ExerciseType.TableTennis],
        [ActivityType.Tennis] = [ExerciseType.Tennis],
        [ActivityType.UnderwaterDiving] = [ExerciseType.ScubaDiving],
        [ActivityType.Volleyball] = [ExerciseType.Volleyball],
        [ActivityType.Walking] = [ExerciseType.Walking],
        [ActivityType.WaterPolo] = [ExerciseType.WaterPolo],
        [ActivityType.Weightlifting] = [ExerciseType.Weightlifting],
        [ActivityType.Yoga] = [ExerciseType.Yoga],
    };

    // Where a watch measures the same activity in another way indoors.
    private static readonly Dictionary<ActivityType, ExerciseType> IndoorTypes = new()
    {
        [ActivityType.Cycling] = ExerciseType.BikingStationary,
        [ActivityType.Rowing] = ExerciseType.RowingMachine,
        [ActivityType.Running] = ExerciseType.RunningTreadmill,
        [ActivityType.StairClimbing] = ExerciseType.StairClimbingMachine,
    };

    // Null when the watch has none.
    public static ExerciseType? Find(
        ActivityType activityType,
        WorkoutOptions options,
        IReadOnlyDictionary<ExerciseType, WatchExercise> watch)
    {
        ExerciseType[] candidates = Candidates.GetValueOrDefault(activityType) ?? [];
        if (activityType == ActivityType.Swimming && options.Swim is not null)
        {
            candidates = [options.Swim.PoolLengthMeters is null ? ExerciseType.SwimmingOpenWater : ExerciseType.SwimmingPool];
        }
        else if (options.Place == WorkoutPlace.Indoor && IndoorTypes.TryGetValue(activityType, out var indoorType))
        {
            candidates = [indoorType, .. candidates];
        }

        return candidates.Where(watch.ContainsKey).Cast<ExerciseType?>().FirstOrDefault();
    }

    public static WorkoutCapabilities GetCapabilities(IReadOnlyDictionary<ExerciseType, WatchExercise> watch)
    {
        var metrics = new Dictionary<ActivityType, IReadOnlyCollection<WorkoutMetric>>();
        var pausedTypes = new HashSet<ActivityType>();
        foreach (var activityType in Candidates.Keys)
        {
            var exerciseType = Find(activityType, WorkoutOptions.Default, watch);
            if (exerciseType is not null)
            {
                var exercise = watch[exerciseType.Value];
                metrics[activityType] = exercise.Metrics;
                if (exercise.CanPauseAutomatically)
                {
                    pausedTypes.Add(activityType);
                }
            }
        }

        return new WorkoutCapabilities(metrics, pausedTypes);
    }
}
