using Kebechet.Types.Health.Enums;

namespace Watchious.Health;

// The records that the watch keeps, which only an Apple Watch has. Any call but the first two throws PermissionException when the user
// wasn't asked, or when the app may not save, and InvalidOperationException when the watch fails.
internal interface IHealthRecordsBackend
{
    Task RequestPermissionAsync(
        IReadOnlyCollection<HealthRecordType> read,
        IReadOnlyCollection<HealthRecordType> write,
        CancellationToken cancellationToken);

    // Nobody tells whether the app may read.
    HealthPermissionStatus GetSaveStatus(HealthRecordType type);

    // The oldest first: those that began in the time.
    Task<IReadOnlyList<HealthSample>> ReadAsync(HealthRecordType type, DateTimeOffset start, DateTimeOffset end);

    // The sums, or the averages, of the parts of the time that have any records. A part begins at the start and is as long as the step.
    Task<IReadOnlyList<HealthSum>> SumUpAsync(HealthRecordType type, DateTimeOffset start, DateTimeOffset end, HealthStep step);

    // All or none, and what each got as its id.
    Task<IReadOnlyList<string>> SaveAsync(IReadOnlyList<HealthSample> samples);

    // From when on the app may read.
    Task<DateTimeOffset> GetEarliestDateAsync(HealthRecordType type);
}

// Named after the HealthDataType of each. watchOS/HealthRecords.swift has the same numbers.
internal enum HealthRecordType
{
    Steps = 0,
    ActiveCaloriesBurned = 1,
    HeartRate = 2,
    RestingHeartRate = 3,
    HeartRateVariabilitySdnn = 4,
    OxygenSaturation = 5,
    Vo2Max = 6,
    Hydration = 7,
    SleepSession = 8,
    MindfulnessSession = 9,
    StateOfMind = 10,
    ActivityRings = 11,
    WorkoutEffort = 12,
}

// How long a part is. All zero for the whole time in one. Months and days follow the calendar, whose days aren't all as long.
internal readonly record struct HealthStep(int Months, int Days, double Seconds);

// A sum or an average. The times are seconds since 1970, as in HealthSample.
internal sealed record HealthSum(double Start, double End, double Value, IReadOnlyList<string> Origins);

// One record, as the watch side tells it and gets it, in JSON on an Apple Watch.
internal sealed record HealthSample
{
    public required HealthRecordType Type { get; init; }

    public string Id { get; init; } = "";

    public required double Start { get; init; }

    public required double End { get; init; }

    // The quantity in the type's unit, a StateOfMindDto's valence, or an effort score.
    public double Value { get; init; }

    // HealthKit's HKCategoryValueSleepAnalysis, or a StateOfMindKind.
    public int Kind { get; init; }

    public IReadOnlyList<int> Labels { get; init; } = [];

    public IReadOnlyList<int> Associations { get; init; } = [];

    // The Id of the WorkoutDto that the effort score is for.
    public string? WorkoutId { get; init; }

    // The session that Kebechet.Maui.Health saved a phase of sleep for (SleepSessions.SessionIdKey).
    public string? SessionId { get; init; }

    // Each heart rate of a sample that has several. Its Value is only their average.
    public IReadOnlyList<HealthValue>? Values { get; init; }

    // The identifier of the app that saved it.
    public string? Origin { get; init; }

    public HealthRings? Rings { get; init; }
}

// The time is in seconds since 1970.
internal sealed record HealthValue(double Time, double Value);

// The goals are null when the user has none, and either the energy or the minutes of the Move ring are.
internal sealed record HealthRings(
    string Day,
    double? Energy,
    double? EnergyGoal,
    double? Move,
    double? MoveGoal,
    double Exercise,
    double? ExerciseGoal,
    double Stand,
    double? StandGoal,
    bool IsPaused);
