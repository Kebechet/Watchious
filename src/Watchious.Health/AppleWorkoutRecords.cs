namespace Watchious.Health;

// What an Apple Watch tells about a workout, as watchOS/AppleWorkouts.swift writes it. The times are seconds since 1970.
internal sealed record AppleWorkoutRecord(
    IReadOnlyList<WorkoutActivityRecord> Activities,
    IReadOnlyList<HeartRateZoneRecord> HeartRateZones,
    double? EffortScore = null,
    string? Probe = null)
{
    public AppleWorkoutDetails ToDetails()
    {
        return new AppleWorkoutDetails
        {
            Activities = [.. Activities.Select(activity => activity.ToActivity())],
            HeartRateZones = [.. HeartRateZones.Select((zone, index) => zone.ToZone(index))],
            Probe = Probe,
            EffortScore = EffortScore is null ? null : (int)Math.Round(EffortScore.Value),
        };
    }
}

// Type is an HKWorkoutActivityType's raw value. Duration is in seconds and without the pauses.
internal sealed record WorkoutActivityRecord(
    int Type,
    bool IsIndoor,
    double Start,
    double Duration,
    double? End = null,
    double? Distance = null,
    double? Energy = null,
    double? AverageHeartRate = null,
    double? MaxHeartRate = null,
    double? MinHeartRate = null)
{
    public WorkoutActivity ToActivity()
    {
        return new WorkoutActivity
        {
            ActivityType = HealthKitActivityTypes.ToActivityType(Type, IsIndoor),
            StartTime = HealthRecordTypes.ToTime(Start),
            EndTime = End is null ? null : HealthRecordTypes.ToTime(End.Value),
            ActiveDuration = TimeSpan.FromSeconds(Duration),
            Distance = Distance,
            EnergyBurned = Energy,
            AverageHeartRate = AverageHeartRate,
            MaxHeartRate = MaxHeartRate,
            MinHeartRate = MinHeartRate,
        };
    }
}

internal sealed record HeartRateZoneRecord(double? Minimum = null, double? Maximum = null, double Seconds = 0)
{
    public HeartRateZone ToZone(int index)
    {
        return new HeartRateZone { Number = index + 1, Minimum = Minimum, Maximum = Maximum, Duration = TimeSpan.FromSeconds(Seconds) };
    }
}
