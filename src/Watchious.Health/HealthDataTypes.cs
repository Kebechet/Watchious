using Kebechet.Types.Health.Enums;

namespace Watchious.Health;

internal static class HealthDataTypes
{
    // What both watches ask the user for.
    public static IReadOnlyCollection<HealthDataType> All { get; } =
        [HealthDataType.ExerciseSession, HealthDataType.HeartRate, HealthDataType.ActiveCaloriesBurned, HealthDataType.Steps];
}
