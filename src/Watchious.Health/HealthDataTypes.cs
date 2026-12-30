using Kebechet.Types.Health.Enums;

namespace Watchious.Health;

internal static class HealthDataTypes
{
    // What both watches ask the user for.
    public static IReadOnlyCollection<HealthDataType> All { get; } =
        [HealthDataType.ExerciseSession, HealthDataType.HeartRate, HealthDataType.ActiveCaloriesBurned, HealthDataType.Steps];

    // What an Apple Watch asks for: also the records that it keeps.
    public static IReadOnlyCollection<HealthDataType> WithRecords { get; } = [.. All.Union(HealthRecordTypes.DataTypes)];

    public static bool IsReadable(HealthDataType dataType)
    {
        return All.Contains(dataType) || HealthRecordTypes.FindReadable(dataType) is not null;
    }

    public static bool IsWritable(HealthDataType dataType)
    {
        return dataType == HealthDataType.ExerciseSession || HealthRecordTypes.FindWritable(dataType) is not null;
    }
}
