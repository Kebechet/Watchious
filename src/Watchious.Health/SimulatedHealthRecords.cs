using System.Globalization;
using Kebechet.Types.Health.Enums;
using Watchious.Essentials;

namespace Watchious.Health;

// What Health has on the Apple Watch of the preview and live mode: a week of a made-up user, the same at each start, what the user did today
// (SimulatedDailyTotals), and what the app has saved since its start.
internal sealed class SimulatedHealthRecords(ISimulatedWatch watch, string? appId) : IHealthRecordsBackend
{
    private const int KeptDays = 7;
    private const string WatchId = "com.apple.health.simulated";
    private const double MoveGoal = 400;
    private const double ExerciseGoal = 30;
    private const double StandGoal = 12;

    private readonly Lock _lock = new();
    private readonly List<HealthSample> _saved = [];

    public SimulatedAppleWorkouts Workouts { get; } = new(watch);

    public Task RequestPermissionAsync(
        IReadOnlyCollection<HealthRecordType> read,
        IReadOnlyCollection<HealthRecordType> write,
        CancellationToken cancellationToken)
    {
        foreach (var access in read.Select(type => type.ToString()).Concat(write.Select(ToWriteAccess)))
        {
            watch.Ask(access);
        }

        return Task.CompletedTask;
    }

    public HealthPermissionStatus GetSaveStatus(HealthRecordType type)
    {
        return watch.IsAllowed(ToWriteAccess(type)) switch
        {
            true => HealthPermissionStatus.Granted,
            false => HealthPermissionStatus.Denied,
            null => HealthPermissionStatus.NotDetermined,
        };
    }

    public Task<IReadOnlyList<HealthSample>> ReadAsync(HealthRecordType type, DateTimeOffset start, DateTimeOffset end)
    {
        return Task.FromResult<IReadOnlyList<HealthSample>>(GetSamples(type, start, end));
    }

    public Task<IReadOnlyList<HealthSum>> SumUpAsync(HealthRecordType type, DateTimeOffset start, DateTimeOffset end, HealthStep step)
    {
        var samples = GetSamples(type, start, end);
        var sums = new List<HealthSum>();
        var isSum = type is HealthRecordType.Steps or HealthRecordType.ActiveCaloriesBurned or HealthRecordType.Hydration;
        for (var partStart = start; partStart < end; partStart = GetPartEnd(partStart, end, step))
        {
            var partEnd = GetPartEnd(partStart, end, step);
            var from = HealthRecordTypes.ToSeconds(partStart);
            var to = HealthRecordTypes.ToSeconds(partEnd);
            var part = samples.Where(sample => sample.Start >= from && sample.Start < to).ToList();
            if (part.Count > 0)
            {
                var value = isSum ? part.Sum(sample => sample.Value) : part.Average(sample => sample.Value);
                sums.Add(new HealthSum(from, to, value, [.. part.Select(sample => sample.Origin).OfType<string>().Distinct()]));
            }
        }

        return Task.FromResult<IReadOnlyList<HealthSum>>(sums);
    }

    public Task<IReadOnlyList<string>> SaveAsync(IReadOnlyList<HealthSample> samples)
    {
        foreach (var effort in samples.Where(sample => sample.Type == HealthRecordType.WorkoutEffort))
        {
            Workouts.SaveEffort(effort.WorkoutId ?? "", (int)effort.Value);
        }

        var saved = samples.Select(sample => sample with { Id = Guid.NewGuid().ToString(), Origin = appId }).ToList();
        lock (_lock)
        {
            _saved.AddRange(saved);
        }

        return Task.FromResult<IReadOnlyList<string>>([.. saved.Select(sample => sample.Id)]);
    }

    public Task<DateTimeOffset> GetEarliestDateAsync(HealthRecordType type)
    {
        return Task.FromResult(GetEarliestDate());
    }

    private DateTimeOffset GetEarliestDate()
    {
        return GetMidnight(watch.Clock.GetLocalNow()).AddDays(-KeptDays);
    }

    private DateTimeOffset GetMidnight(DateTimeOffset time)
    {
        var day = time.Date;
        return new DateTimeOffset(day, watch.Clock.LocalTimeZone.GetUtcOffset(day));
    }

    private static DateTimeOffset GetPartEnd(DateTimeOffset start, DateTimeOffset end, HealthStep step)
    {
        return step == default ? end : start.AddMonths(step.Months).AddDays(step.Days).AddSeconds(step.Seconds);
    }

    private List<HealthSample> GetSamples(HealthRecordType type, DateTimeOffset start, DateTimeOffset end)
    {
        var isAllowed = watch.IsAllowed(type.ToString());
        if (isAllowed is null)
        {
            throw new PermissionException($"The app hasn't asked the user for {type}.");
        }

        var from = HealthRecordTypes.ToSeconds(start);
        var to = HealthRecordTypes.ToSeconds(end);
        List<HealthSample> samples;
        lock (_lock)
        {
            // An app always reads what it saved itself.
            samples = [.. _saved.Where(sample => sample.Type == type)];
        }

        if (isAllowed == true)
        {
            samples.AddRange(CreateWeek(type));
        }

        return [.. samples.Where(sample => sample.Start >= from && sample.Start < to).OrderBy(sample => sample.Start)];
    }

    private IEnumerable<HealthSample> CreateWeek(HealthRecordType type)
    {
        var now = watch.Clock.GetLocalNow();
        for (var midnight = GetEarliestDate(); midnight <= now; midnight = midnight.AddDays(1))
        {
            foreach (var sample in CreateDay(type, midnight, now))
            {
                if (sample.End <= HealthRecordTypes.ToSeconds(now))
                {
                    yield return sample;
                }
            }
        }
    }

    private IEnumerable<HealthSample> CreateDay(HealthRecordType type, DateTimeOffset midnight, DateTimeOffset now)
    {
        // The same for the same day, from 0 to 1.
        var random = new Random(midnight.DayOfYear);
        var share = random.NextDouble();
        var isToday = midnight.Date == now.Date;
        var steps = isToday ? SimulatedDailyTotals.GetSteps(watch) : 4_000 + Math.Round(share * 8_000);
        switch (type)
        {
            case HealthRecordType.Steps or HealthRecordType.ActiveCaloriesBurned when isToday:
                yield return Create(type, midnight, now - midnight, type == HealthRecordType.Steps ? steps : steps * SimulatedDailyTotals.StepEnergy);
                break;

            case HealthRecordType.Steps or HealthRecordType.ActiveCaloriesBurned:
                const int walkingHours = 12;
                for (var hour = 0; hour < walkingHours; hour++)
                {
                    var hourSteps = Math.Floor(steps / walkingHours);
                    var value = type == HealthRecordType.Steps ? hourSteps : hourSteps * SimulatedDailyTotals.StepEnergy;
                    yield return Create(type, midnight.AddHours(8 + hour), TimeSpan.FromMinutes(20), value);
                }

                break;

            case HealthRecordType.HeartRate:
                for (var minutes = 0; minutes < 24 * 60; minutes += 10)
                {
                    var isAsleep = minutes < 7 * 60;
                    yield return Create(type, midnight.AddMinutes(minutes), TimeSpan.Zero, Math.Round((isAsleep ? 52 : 70) + random.NextDouble() * 12));
                }

                break;

            case HealthRecordType.RestingHeartRate:
                yield return Create(type, midnight.AddHours(7), TimeSpan.Zero, Math.Round(56 + share * 6));
                break;

            case HealthRecordType.HeartRateVariabilitySdnn:
                for (var hour = 3; hour < 24; hour += 6)
                {
                    yield return Create(type, midnight.AddHours(hour), TimeSpan.FromMinutes(1), Math.Round(35 + random.NextDouble() * 40));
                }

                break;

            case HealthRecordType.OxygenSaturation:
                for (var hour = 1; hour < 24; hour += 4)
                {
                    yield return Create(type, midnight.AddHours(hour), TimeSpan.Zero, 95 + Math.Round(random.NextDouble() * 4));
                }

                break;

            case HealthRecordType.Vo2Max when midnight.DayOfYear % 3 == 0:
                yield return Create(type, midnight.AddHours(18), TimeSpan.Zero, Math.Round(40 + share * 2, 1));
                break;

            case HealthRecordType.SleepSession:
                foreach (var sample in CreateNight(midnight, share))
                {
                    yield return sample;
                }

                break;

            case HealthRecordType.ActivityRings:
                var day = midnight.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var exercise = Math.Round(steps / 250);
                var stand = isToday ? Math.Clamp(now.Hour - 7, 0, 14) : 10 + Math.Round(share * 4);
                yield return Create(type, midnight, TimeSpan.Zero, 0) with
                {
                    Rings = new HealthRings(day, steps * SimulatedDailyTotals.StepEnergy, MoveGoal, null, null, exercise, ExerciseGoal, stand, StandGoal, IsPaused: false),
                };
                break;
        }
    }

    // The night that ends on this day.
    private static IEnumerable<HealthSample> CreateNight(DateTimeOffset midnight, double share)
    {
        // HealthKit's numbers.
        const int awake = 2, core = 3, deep = 4, rem = 5;
        (int Stage, int Minutes)[] cycle = [(core, 25), (deep, 25), (core, 20), (rem, 20), (awake, 2)];
        var time = midnight.AddMinutes(-45 + share * 90);
        for (var cycleNumber = 0; cycleNumber < 5; cycleNumber++)
        {
            foreach (var (stage, minutes) in cycle)
            {
                yield return Create(HealthRecordType.SleepSession, time, TimeSpan.FromMinutes(minutes), 0) with { Kind = stage };
                time = time.AddMinutes(minutes);
            }
        }
    }

    private static HealthSample Create(HealthRecordType type, DateTimeOffset start, TimeSpan duration, double value)
    {
        return new HealthSample
        {
            Type = type,
            Id = $"{type}-{start.ToUnixTimeSeconds()}",
            Start = HealthRecordTypes.ToSeconds(start),
            End = HealthRecordTypes.ToSeconds(start + duration),
            Value = value,
            Origin = WatchId,
        };
    }

    // To read, it is the type's own name, which IHealthService.RequestPermissions and Today.RequestPermission use too.
    internal static string ToWriteAccess(HealthRecordType type)
    {
        return $"Save{type}";
    }
}
