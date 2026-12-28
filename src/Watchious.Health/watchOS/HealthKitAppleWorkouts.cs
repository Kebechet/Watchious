using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;
using Kebechet.Types.Health.Enums;
using Microsoft.Extensions.Logging;

namespace Watchious.Health;

// A workout's sports and heart rate zones through the SwiftUI host (watchOS/AppleWorkouts.swift).
internal sealed partial class HealthKitAppleWorkouts : IAppleWorkoutBackend
{
    // The registered instance, which the native callback (static by nature) reaches. The service is a singleton.
    private static HealthKitAppleWorkouts? _current;

    private readonly ILogger _logger;

    public unsafe HealthKitAppleWorkouts(ILogger logger)
    {
        _logger = logger;
        _current = this;
        SetCallback(&OnZone);
    }

    public Action<HeartRateZone>? HeartRateZoneChanged { get; set; }

    public Task BeginActivityAsync(ActivityType activityType, Swim? swim)
    {
        var type = HealthKitActivityTypes.Find(activityType)
            ?? throw new InvalidOperationException($"An Apple Watch doesn't measure {activityType} in a workout.");
        return HealthKitAnswers.AskAsync(token => BeginActivity(type.RawValue, type.IsIndoor ? 1 : 0, swim?.PoolLengthMeters ?? 0, token));
    }

    public async Task<AppleWorkoutDetails?> GetDetailsAsync(string? workoutId)
    {
        var json = await HealthKitAnswers.AskAsync(token => GetDetails(workoutId, token));
        return JsonSerializer.Deserialize(json, HealthRecordsJson.Default.IReadOnlyListAppleWorkoutRecord)?.FirstOrDefault()?.ToDetails();
    }

    public async Task<IReadOnlyList<HeartRateZone>> GetHeartRateZonesAsync()
    {
        var json = await HealthKitAnswers.AskAsync(GetZones);
        var zones = JsonSerializer.Deserialize(json, HealthRecordsJson.Default.IReadOnlyListHeartRateZoneRecord) ?? [];
        return [.. zones.Select((zone, index) => zone.ToZone(index))];
    }

    // Exceptions must not escape into Swift.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnZone(int index, double minimum, double maximum, double seconds)
    {
        try
        {
            var zone = new HeartRateZoneRecord(ToNullable(minimum), ToNullable(maximum), seconds);
            _current?.HeartRateZoneChanged?.Invoke(zone.ToZone(index));
        }
        catch (Exception exception)
        {
            _current?._logger.LogError(exception, "A HealthKit callback threw.");
        }
    }

    private static double? ToNullable(double value)
    {
        return double.IsNaN(value) ? null : value;
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_health_set_zone_callback")]
    private static unsafe partial void SetCallback(delegate* unmanaged[Cdecl]<int, double, double, double, void> onZone);

    // poolLengthMeters is 0 for anything but a swim in a pool.
    [LibraryImport("__Internal", EntryPoint = "watchious_health_begin_activity")]
    private static partial void BeginActivity(int activityType, int isIndoor, double poolLengthMeters, long token);

    // The running workout's without an id. Answers with one record or none.
    [LibraryImport("__Internal", EntryPoint = "watchious_health_get_workout_details", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void GetDetails(string? workoutId, long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_health_get_heart_rate_zones")]
    private static partial void GetZones(long token);
}
