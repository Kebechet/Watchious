using Kebechet.Types.Health.Enums;
using Watchious.Essentials;

namespace Watchious.Health;

// The sports, heart rate zones and effort scores of the workouts on the preview's and live mode's Apple Watch, since the start of the app.
// SimulatedHealthBackend measures.
internal sealed class SimulatedAppleWorkouts(ISimulatedWatch watch) : IAppleWorkoutBackend
{
    // Where one zone ends and the next begins, in beats per minute: for the 40 years of a made-up user.
    private static readonly double[] ZoneBoundaries = [128, 140, 152, 164];

    private readonly Lock _lock = new();
    private readonly Dictionary<string, AppleWorkoutDetails> _saved = [];
    private Workout? _workout;
    private Action? _measure;

    public Action<HeartRateZone>? HeartRateZoneChanged { get; set; }

    // measure adds what the user did until now, so that the next sport doesn't get what belongs to the one before.
    public void Start(string id, ActivityType activityType, Action measure)
    {
        lock (_lock)
        {
            _measure = measure;
            _workout = new Workout(id, new Sport(activityType, watch.Clock.GetUtcNow()));
        }
    }

    // What the user did since the last time. The heart rate is null when the user hasn't allowed it.
    public void Add(TimeSpan time, double distance, double energy, double? heartRate)
    {
        lock (_lock)
        {
            if (_workout is null)
            {
                return;
            }

            _workout.Own.Add(time, distance, energy, heartRate);
            _workout.Sports.LastOrDefault()?.Add(time, distance, energy, heartRate);
            if (heartRate is not null)
            {
                var zone = ZoneBoundaries.Count(boundary => heartRate >= boundary);
                _workout.Zones[zone] += time;
                _workout.HasNewZone |= zone != _workout.LastZone;
                _workout.LastZone = zone;
            }
        }
    }

    public void ReportNewZone()
    {
        HeartRateZone zone;
        lock (_lock)
        {
            if (_workout?.LastZone is null || !_workout.HasNewZone)
            {
                return;
            }

            _workout.HasNewZone = false;
            zone = CreateZone(_workout.LastZone.Value, _workout.Zones[_workout.LastZone.Value]);
        }

        HeartRateZoneChanged?.Invoke(zone);
    }

    public void End(bool isSaved)
    {
        lock (_lock)
        {
            if (_workout is not null && isSaved)
            {
                (_workout.Sports.LastOrDefault() ?? _workout.Own).EndTime = watch.Clock.GetUtcNow();
                _saved[_workout.Id] = CreateDetails(_workout);
            }

            _workout = null;
        }
    }

    public void SaveEffort(string workoutId, int score)
    {
        lock (_lock)
        {
            if (!_saved.TryGetValue(workoutId, out var details))
            {
                throw new InvalidOperationException($"Health has no workout {workoutId} of this app.");
            }

            _saved[workoutId] = details with { EffortScore = score };
        }
    }

    public Task BeginActivityAsync(ActivityType activityType, Swim? swim)
    {
        _measure?.Invoke();
        lock (_lock)
        {
            var workout = _workout ?? throw new InvalidOperationException("No workout runs.");
            var now = watch.Clock.GetUtcNow();
            if (workout.Sports.Count > 0)
            {
                workout.Sports[^1].EndTime = now;
            }

            workout.Sports.Add(new Sport(activityType, now));
        }

        return Task.CompletedTask;
    }

    public Task<AppleWorkoutDetails?> GetDetailsAsync(string? workoutId)
    {
        _measure?.Invoke();
        lock (_lock)
        {
            return Task.FromResult(workoutId is not null
                ? _saved.GetValueOrDefault(workoutId)
                : _workout is null ? null : CreateDetails(_workout));
        }
    }

    public Task<IReadOnlyList<HeartRateZone>> GetHeartRateZonesAsync()
    {
        return Task.FromResult<IReadOnlyList<HeartRateZone>>([.. Enumerable.Range(0, ZoneBoundaries.Length + 1).Select(zone => CreateZone(zone, default))]);
    }

    private static AppleWorkoutDetails CreateDetails(Workout workout)
    {
        IReadOnlyList<Sport> sports = workout.Sports.Count > 0 ? workout.Sports : [workout.Own];
        return new AppleWorkoutDetails
        {
            Activities = [.. sports.Select(sport => sport.ToActivity())],
            HeartRateZones = workout.LastZone is null ? [] : [.. workout.Zones.Select((time, zone) => CreateZone(zone, time))],
        };
    }

    private static HeartRateZone CreateZone(int index, TimeSpan duration)
    {
        return new HeartRateZone
        {
            Number = index + 1,
            Minimum = index == 0 ? null : ZoneBoundaries[index - 1],
            Maximum = index == ZoneBoundaries.Length ? null : ZoneBoundaries[index],
            Duration = duration,
        };
    }

    private sealed class Workout(string id, Sport own)
    {
        public string Id => id;

        public Sport Own => own;

        // Those that the app began.
        public List<Sport> Sports { get; } = [];

        public TimeSpan[] Zones { get; } = new TimeSpan[ZoneBoundaries.Length + 1];

        public int? LastZone { get; set; }

        public bool HasNewZone { get; set; }
    }

    private sealed class Sport(ActivityType activityType, DateTimeOffset startTime)
    {
        private readonly bool _hasDistance = (HealthKitActivityTypes.Find(activityType)?.Distance ?? HealthKitTypes.None) != HealthKitTypes.None;
        private TimeSpan _duration;
        private double _distance;
        private double _energy;
        private HeartRateStats _heartRates;

        public DateTimeOffset? EndTime { get; set; }

        public void Add(TimeSpan time, double distance, double energy, double? heartRate)
        {
            _duration += time;
            _distance += distance;
            _energy += energy;
            _heartRates = heartRate is null ? _heartRates : _heartRates.Add(heartRate.Value);
        }

        public WorkoutActivity ToActivity()
        {
            return new WorkoutActivity
            {
                ActivityType = activityType,
                StartTime = startTime.ToLocalTime(),
                EndTime = EndTime?.ToLocalTime(),
                ActiveDuration = _duration,
                Distance = _hasDistance ? _distance : null,
                EnergyBurned = _energy,
                AverageHeartRate = _heartRates.Average,
                MaxHeartRate = _heartRates.Max,
                MinHeartRate = _heartRates.Min,
            };
        }
    }
}
