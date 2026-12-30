using System.Globalization;
using Kebechet.Types.Health.Constants;
using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.HealthKit;
using Kebechet.Types.Health.Models.Metrics;
using Kebechet.Types.Health.Models.Metrics.Write;

namespace Watchious.Health;

// Which record of the watch each of the apps' types is, and how one becomes the other.
internal static class HealthRecordTypes
{
    // What an app can read. Create gets what the watch has, the oldest first, and gives the apps' records in the same order.
    internal sealed record Readable(
        HealthRecordType Type,
        HealthDataType DataType,
        string? Unit,
        bool IsSummable,
        Func<IReadOnlyList<HealthSample>, HealthDataSdk, IEnumerable<HealthMetricBase>> Create);

    // What an app can save. Create throws ArgumentException for values that Health doesn't take.
    internal sealed record Writable(HealthRecordType Type, HealthDataType DataType, Func<IHealthWritable, HealthSample> Create);

    private static readonly Dictionary<Type, Readable> ReadTypes = new()
    {
        [typeof(StepsDto)] = new(HealthRecordType.Steps, HealthDataType.Steps, null, true, OfEach((sample, sdk) => new StepsDto
        {
            Id = sample.Id, DataSdk = sdk, DataOrigin = sample.Origin, Timestamp = ToTime(sample.Start),
            Count = (long)Math.Round(sample.Value),
            StartTime = ToTime(sample.Start),
            EndTime = ToTime(sample.End),
        })),
        [typeof(ActiveCaloriesBurnedDto)] = new(HealthRecordType.ActiveCaloriesBurned, HealthDataType.ActiveCaloriesBurned, Units.Kilocalorie, true, OfEach((sample, sdk) => new ActiveCaloriesBurnedDto
        {
            Id = sample.Id, DataSdk = sdk, DataOrigin = sample.Origin, Timestamp = ToTime(sample.Start),
            Energy = sample.Value,
            Unit = Units.Kilocalorie,
            StartTime = ToTime(sample.Start),
            EndTime = ToTime(sample.End),
        })),
        [typeof(HeartRateDto)] = new(HealthRecordType.HeartRate, HealthDataType.HeartRate, Units.BeatsPerMinute, true, OfEach((sample, sdk) => new HeartRateDto
        {
            Id = sample.Id, DataSdk = sdk, DataOrigin = sample.Origin, Timestamp = ToTime(sample.Start),
            Samples = ToHeartRates(sample),
            Unit = Units.BeatsPerMinute,
            StartTime = ToTime(sample.Start),
            EndTime = ToTime(sample.End),
        })),
        [typeof(RestingHeartRateDto)] = new(HealthRecordType.RestingHeartRate, HealthDataType.RestingHeartRate, Units.BeatsPerMinute, true, OfEach((sample, sdk) => new RestingHeartRateDto
        {
            Id = sample.Id, DataSdk = sdk, DataOrigin = sample.Origin, Timestamp = ToTime(sample.Start),
            BeatsPerMinute = sample.Value,
            Unit = Units.BeatsPerMinute,
        })),
        [typeof(HeartRateVariabilitySdnnDto)] = new(HealthRecordType.HeartRateVariabilitySdnn, HealthDataType.HeartRateVariabilitySdnn, Units.Millisecond, true, OfEach((sample, sdk) => new HeartRateVariabilitySdnnDto
        {
            Id = sample.Id, DataSdk = sdk, DataOrigin = sample.Origin, Timestamp = ToTime(sample.Start),
            Milliseconds = sample.Value,
            Unit = Units.Millisecond,
        })),
        [typeof(OxygenSaturationDto)] = new(HealthRecordType.OxygenSaturation, HealthDataType.OxygenSaturation, Units.Percent, true, OfEach((sample, sdk) => new OxygenSaturationDto
        {
            Id = sample.Id, DataSdk = sdk, DataOrigin = sample.Origin, Timestamp = ToTime(sample.Start),
            Percentage = sample.Value,
            Unit = Units.Percent,
        })),
        [typeof(Vo2MaxDto)] = new(HealthRecordType.Vo2Max, HealthDataType.Vo2Max, Units.Vo2Max, true, OfEach((sample, sdk) => new Vo2MaxDto
        {
            Id = sample.Id, DataSdk = sdk, DataOrigin = sample.Origin, Timestamp = ToTime(sample.Start),
            Value = sample.Value,
            Unit = Units.Vo2Max,
        })),
        [typeof(HydrationDto)] = new(HealthRecordType.Hydration, HealthDataType.Hydration, Units.Liter, true, OfEach((sample, sdk) => new HydrationDto
        {
            Id = sample.Id, DataSdk = sdk, DataOrigin = sample.Origin, Timestamp = ToTime(sample.Start),
            Volume = sample.Value,
            Unit = Units.Liter,
            StartTime = ToTime(sample.Start),
            EndTime = ToTime(sample.End),
        })),
        [typeof(SleepSessionDto)] = new(HealthRecordType.SleepSession, HealthDataType.SleepSession, null, false, ToSleepSessions),
        [typeof(MindfulnessSessionDto)] = new(HealthRecordType.MindfulnessSession, HealthDataType.MindfulnessSession, null, false, OfEach((sample, sdk) => new MindfulnessSessionDto
        {
            Id = sample.Id, DataSdk = sdk, DataOrigin = sample.Origin, Timestamp = ToTime(sample.Start),
            StartTime = ToTime(sample.Start),
            EndTime = ToTime(sample.End),
        })),
        [typeof(StateOfMindDto)] = new(HealthRecordType.StateOfMind, HealthDataType.StateOfMind, null, false, OfEach((sample, sdk) => new StateOfMindDto
        {
            Id = sample.Id, DataSdk = sdk, DataOrigin = sample.Origin, Timestamp = ToTime(sample.Start),
            Kind = (StateOfMindKind)sample.Kind,
            Valence = sample.Value,
            Labels = [.. sample.Labels.Select(label => (StateOfMindLabel)label)],
            Associations = [.. sample.Associations.Select(association => (StateOfMindAssociation)association)],
        })),
        [typeof(ActivityRingsDto)] = new(HealthRecordType.ActivityRings, HealthDataType.ActivityRings, null, false, OfEach(CreateRings)),
    };

    private static readonly Dictionary<Type, Writable> WriteTypes = new()
    {
        [typeof(MindfulnessSessionWriteData)] = new(HealthRecordType.MindfulnessSession, HealthDataType.MindfulnessSession, item =>
        {
            var session = (MindfulnessSessionWriteData)item;
            EnsureInOrder(session);

            return new HealthSample
            {
                Type = HealthRecordType.MindfulnessSession, Start = ToSeconds(session.StartTime), End = ToSeconds(session.EndTime),
            };
        }),
        [typeof(HydrationWriteData)] = new(HealthRecordType.Hydration, HealthDataType.Hydration, item =>
        {
            var hydration = (HydrationWriteData)item;
            if (!(hydration.Volume >= 0) || double.IsInfinity(hydration.Volume))
            {
                throw new ArgumentException($"{hydration.Volume.ToString(CultureInfo.InvariantCulture)} liters of water can't be saved.");
            }

            EnsureInOrder(hydration);
            return new HealthSample
            {
                Type = HealthRecordType.Hydration, Start = ToSeconds(hydration.StartTime), End = ToSeconds(hydration.EndTime), Value = hydration.Volume,
            };
        }),
        [typeof(StateOfMindWriteData)] = new(HealthRecordType.StateOfMind, HealthDataType.StateOfMind, item =>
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
        [typeof(WorkoutEffortWriteData)] = new(HealthRecordType.WorkoutEffort, HealthDataType.WorkoutEffort, item =>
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
        return readable.IsSummable
            ? readable
            : throw NotSupported(type, "add up", ReadTypes.Where(other => other.Value.IsSummable).Select(other => other.Key));
    }

    public static Writable GetWritable(Type type)
    {
        return WriteTypes.GetValueOrDefault(type) ?? throw NotSupported(type, "save", WriteTypes.Keys);
    }

    public static IEnumerable<HealthDataType> DataTypes =>
        ReadTypes.Values.Select(readable => readable.DataType).Union(WriteTypes.Values.Select(writable => writable.DataType));

    // Null for what an app can't read.
    public static HealthRecordType? FindReadable(HealthDataType dataType)
    {
        return ReadTypes.Values.FirstOrDefault(readable => readable.DataType == dataType)?.Type;
    }

    // Null for what an app can't save.
    public static HealthRecordType? FindWritable(HealthDataType dataType)
    {
        return WriteTypes.Values.FirstOrDefault(writable => writable.DataType == dataType)?.Type;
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

    private static Func<IReadOnlyList<HealthSample>, HealthDataSdk, IEnumerable<HealthMetricBase>> OfEach(Func<HealthSample, HealthDataSdk, HealthMetricBase> create)
    {
        return (samples, sdk) => samples.Select(sample => create(sample, sdk));
    }

    private static IReadOnlyList<HeartRateSample> ToHeartRates(HealthSample sample)
    {
        return sample.Values is null
            ? [new HeartRateSample { Timestamp = ToTime(sample.Start), BeatsPerMinute = sample.Value }]
            : [.. sample.Values.Select(value => new HeartRateSample { Timestamp = ToTime(value.Time), BeatsPerMinute = value.Value })];
    }

    private static IEnumerable<SleepSessionDto> ToSleepSessions(IReadOnlyList<HealthSample> samples, HealthDataSdk sdk)
    {
        return SleepSessions
            .Group(samples.Select(sample => new SleepSample
            {
                Id = sample.Id, Source = sample.Origin, SessionId = sample.SessionId,
                StartTime = ToTime(sample.Start), EndTime = ToTime(sample.End), Type = ToSleepStageType(sample.Kind),
            }))
            .Select(session => new SleepSessionDto
            {
                Id = session[0].Id, DataSdk = sdk, DataOrigin = session[0].Source, Timestamp = session[0].StartTime,
                StartTime = session[0].StartTime,
                EndTime = session.Max(sample => sample.EndTime),
                Stages = SleepSessions.ToStages(session),
            })
            .OrderBy(session => session.StartTime);
    }

    // https://developer.apple.com/documentation/healthkit/hkcategoryvaluesleepanalysis
    private static SleepStageType ToSleepStageType(int sleepAnalysis)
    {
        return sleepAnalysis switch
        {
            1 => SleepStageType.Sleeping,
            2 => SleepStageType.Awake,
            3 => SleepStageType.Light,
            4 => SleepStageType.Deep,
            5 => SleepStageType.Rem,
            // In bed
            _ => SleepStageType.Unknown,
        };
    }

    private static void EnsureInOrder(HealthWriteRangeData item)
    {
        if (item.EndTime < item.StartTime)
        {
            throw new ArgumentException($"It ends at {item.EndTime:O}, before it starts at {item.StartTime:O}.");
        }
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
