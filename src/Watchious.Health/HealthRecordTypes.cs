using System.Globalization;
using Kebechet.Types.Health.Constants;
using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Models.Metrics;

namespace Watchious.Health;

// Which record of the watch each of the apps' types is, and how one becomes the other.
internal static class HealthRecordTypes
{
    // What an app can read. DataType is null for what can't be added up: Kebechet.Types.Health's results name one.
    internal sealed record Readable(
        HealthRecordType Type,
        HealthDataType? DataType,
        string? Unit,
        Func<HealthSample, HealthDataSdk, HealthMetricBase> Create);

    // What an app can save. Create throws ArgumentException for values that Health doesn't take.
    internal sealed record Writable(HealthRecordType Type, Func<IHealthWritable, HealthSample> Create);

    private static readonly Dictionary<Type, Readable> ReadTypes = new()
    {
        [typeof(StepsDto)] = new(HealthRecordType.Steps, HealthDataType.Steps, null, (sample, sdk) => new StepsDto
        {
            Id = sample.Id, DataSdk = sdk, DataOrigin = sample.Origin, Timestamp = ToTime(sample.Start),
            Count = (long)Math.Round(sample.Value),
            StartTime = ToTime(sample.Start),
            EndTime = ToTime(sample.End),
        }),
        [typeof(ActiveCaloriesBurnedDto)] = new(HealthRecordType.ActiveEnergy, HealthDataType.ActiveCaloriesBurned, Units.Kilocalorie, (sample, sdk) => new ActiveCaloriesBurnedDto
        {
            Id = sample.Id, DataSdk = sdk, DataOrigin = sample.Origin, Timestamp = ToTime(sample.Start),
            Energy = sample.Value,
            Unit = Units.Kilocalorie,
            StartTime = ToTime(sample.Start),
            EndTime = ToTime(sample.End),
        }),
        [typeof(HeartRateDto)] = new(HealthRecordType.HeartRate, HealthDataType.HeartRate, Units.BeatsPerMinute, (sample, sdk) => new HeartRateDto
        {
            Id = sample.Id, DataSdk = sdk, DataOrigin = sample.Origin, Timestamp = ToTime(sample.Start),
            BeatsPerMinute = sample.Value,
            Unit = Units.BeatsPerMinute,
        }),
        [typeof(RestingHeartRateDto)] = new(HealthRecordType.RestingHeartRate, HealthDataType.RestingHeartRate, Units.BeatsPerMinute, (sample, sdk) => new RestingHeartRateDto
        {
            Id = sample.Id, DataSdk = sdk, DataOrigin = sample.Origin, Timestamp = ToTime(sample.Start),
            BeatsPerMinute = sample.Value,
            Unit = Units.BeatsPerMinute,
        }),
        [typeof(HeartRateVariabilityDto)] = new(HealthRecordType.HeartRateVariability, null, null, (sample, sdk) => new HeartRateVariabilityDto
        {
            Id = sample.Id, DataSdk = sdk, DataOrigin = sample.Origin, Timestamp = ToTime(sample.Start),
            Milliseconds = sample.Value,
        }),
        [typeof(OxygenSaturationDto)] = new(HealthRecordType.OxygenSaturation, HealthDataType.OxygenSaturation, Units.Percent, (sample, sdk) => new OxygenSaturationDto
        {
            Id = sample.Id, DataSdk = sdk, DataOrigin = sample.Origin, Timestamp = ToTime(sample.Start),
            Percentage = sample.Value,
            Unit = Units.Percent,
        }),
        [typeof(Vo2MaxDto)] = new(HealthRecordType.Vo2Max, HealthDataType.Vo2Max, Units.Vo2Max, (sample, sdk) => new Vo2MaxDto
        {
            Id = sample.Id, DataSdk = sdk, DataOrigin = sample.Origin, Timestamp = ToTime(sample.Start),
            Value = sample.Value,
            Unit = Units.Vo2Max,
        }),
        [typeof(HydrationDto)] = new(HealthRecordType.Hydration, HealthDataType.Hydration, Units.Liter, (sample, sdk) => new HydrationDto
        {
            Id = sample.Id, DataSdk = sdk, DataOrigin = sample.Origin, Timestamp = ToTime(sample.Start),
            Volume = sample.Value,
            Unit = Units.Liter,
            StartTime = ToTime(sample.Start),
            EndTime = ToTime(sample.End),
        }),
        [typeof(SleepDto)] = new(HealthRecordType.Sleep, null, null, (sample, sdk) => new SleepDto
        {
            Id = sample.Id, DataSdk = sdk, DataOrigin = sample.Origin, Timestamp = ToTime(sample.Start),
            Stage = (SleepStage)sample.Kind,
            StartTime = ToTime(sample.Start),
            EndTime = ToTime(sample.End),
        }),
        [typeof(MindfulSessionDto)] = new(HealthRecordType.MindfulSession, null, null, (sample, sdk) => new MindfulSessionDto
        {
            Id = sample.Id, DataSdk = sdk, DataOrigin = sample.Origin, Timestamp = ToTime(sample.Start),
            StartTime = ToTime(sample.Start),
            EndTime = ToTime(sample.End),
        }),
        [typeof(StateOfMindDto)] = new(HealthRecordType.StateOfMind, null, null, (sample, sdk) => new StateOfMindDto
        {
            Id = sample.Id, DataSdk = sdk, DataOrigin = sample.Origin, Timestamp = ToTime(sample.Start),
            Kind = (StateOfMindKind)sample.Kind,
            Valence = sample.Value,
            Labels = [.. sample.Labels.Select(label => (StateOfMindLabel)label)],
            Associations = [.. sample.Associations.Select(association => (StateOfMindAssociation)association)],
        }),
        [typeof(ActivityRingsDto)] = new(HealthRecordType.ActivityRings, null, null, CreateRings),
    };

    private static readonly Dictionary<Type, Writable> WriteTypes = new()
    {
        [typeof(MindfulSessionWriteData)] = new(HealthRecordType.MindfulSession, item =>
        {
            var session = (MindfulSessionWriteData)item;
            if (session.EndTime < session.StartTime)
            {
                throw new ArgumentException($"The session ends at {session.EndTime:O}, before it starts at {session.StartTime:O}.");
            }

            return new HealthSample
            {
                Type = HealthRecordType.MindfulSession, Start = ToSeconds(session.StartTime), End = ToSeconds(session.EndTime),
            };
        }),
        [typeof(HydrationWriteData)] = new(HealthRecordType.Hydration, item =>
        {
            var hydration = (HydrationWriteData)item;
            if (!(hydration.Volume >= 0) || double.IsInfinity(hydration.Volume))
            {
                throw new ArgumentException($"{hydration.Volume.ToString(CultureInfo.InvariantCulture)} liters of water can't be saved.");
            }

            var time = ToSeconds(hydration.Timestamp);
            return new HealthSample { Type = HealthRecordType.Hydration, Start = time, End = time, Value = hydration.Volume };
        }),
        [typeof(StateOfMindWriteData)] = new(HealthRecordType.StateOfMind, item =>
        {
            var state = (StateOfMindWriteData)item;
            if (!(state.Valence >= -1 && state.Valence <= 1))
            {
                throw new ArgumentException($"The valence is {state.Valence.ToString(CultureInfo.InvariantCulture)}, and must be from -1 to 1.");
            }

            var time = ToSeconds(state.Timestamp);
            return new HealthSample
            {
                Type = HealthRecordType.StateOfMind, Start = time, End = time, Value = state.Valence, Kind = (int)state.Kind,
                Labels = [.. state.Labels.Distinct().Select(label => (int)label)],
                Associations = [.. state.Associations.Distinct().Select(association => (int)association)],
            };
        }),
        [typeof(WorkoutEffortWriteData)] = new(HealthRecordType.WorkoutEffort, item =>
        {
            var effort = (WorkoutEffortWriteData)item;
            if (effort.Score is < 1 or > 10)
            {
                throw new ArgumentException($"The effort score is {effort.Score.ToString(CultureInfo.InvariantCulture)}, and must be from 1 to 10.");
            }

            // The watch gives it the workout's time.
            return new HealthSample { Type = HealthRecordType.WorkoutEffort, Start = 0, End = 0, Value = effort.Score, WorkoutId = effort.WorkoutId };
        }),
    };

    public static Readable GetReadable(Type type)
    {
        return ReadTypes.GetValueOrDefault(type) ?? throw NotSupported(type, "read", ReadTypes.Keys);
    }

    // For the sums and averages.
    public static Readable GetSummable(Type type)
    {
        var readable = GetReadable(type);
        return readable.DataType is not null
            ? readable
            : throw NotSupported(type, "add up", ReadTypes.Where(other => other.Value.DataType is not null).Select(other => other.Key));
    }

    public static Writable GetWritable(Type type)
    {
        return WriteTypes.GetValueOrDefault(type) ?? throw NotSupported(type, "save", WriteTypes.Keys);
    }

    public static bool IsWritable(Type type)
    {
        return WriteTypes.ContainsKey(type);
    }

    // In the watch's time zone, as an app shows it.
    public static DateTimeOffset ToTime(double seconds)
    {
        return ToTime(seconds, TimeZoneInfo.Local);
    }

    public static DateTimeOffset ToTime(double seconds, TimeZoneInfo timeZone)
    {
        return TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds((long)Math.Round(seconds * 1000)), timeZone);
    }

    public static double ToSeconds(DateTimeOffset time)
    {
        return time.ToUnixTimeMilliseconds() / 1000.0;
    }

    private static ActivityRingsDto CreateRings(HealthSample sample, HealthDataSdk sdk)
    {
        var rings = sample.Rings ?? throw new InvalidOperationException("The rings are missing.");
        return new ActivityRingsDto
        {
            Id = rings.Day,
            DataSdk = sdk,
            Timestamp = ToTime(sample.Start),
            Day = DateOnly.ParseExact(rings.Day, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            EnergyBurned = rings.Energy,
            EnergyBurnedGoal = rings.EnergyGoal,
            MoveMinutes = rings.Move,
            MoveMinutesGoal = rings.MoveGoal,
            ExerciseMinutes = rings.Exercise,
            ExerciseMinutesGoal = rings.ExerciseGoal,
            StandHours = (int)Math.Round(rings.Stand),
            StandHoursGoal = rings.StandGoal is null ? null : (int)Math.Round(rings.StandGoal.Value),
            IsPaused = rings.IsPaused,
        };
    }

    private static NotSupportedException NotSupported(Type type, string verb, IEnumerable<Type> supported)
    {
        return new NotSupportedException($"Watchious.Health can't {verb} {type.Name}. It can {verb} {string.Join(", ", supported.Select(other => other.Name))}.");
    }
}
