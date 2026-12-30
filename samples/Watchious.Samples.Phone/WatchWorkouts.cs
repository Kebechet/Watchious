#if ANDROID
using System.Text.Json;
using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Models;
using Kebechet.Types.Health.Models.Metrics;
using Maui.Health.Services;

namespace Watchious.Samples.Phone;

// The workouts that the watch finished, on their way to Health Connect. Only for Android: an Apple Watch's workouts come to the
// iPhone's Health app by themselves. A workout waits in a file until the user has allowed the app to write workouts. One that arrives
// twice is written twice, which replaces it.
public sealed class WatchWorkouts(IHealthService health)
{
    private static readonly HealthPermissionDto Workouts = ToWrite(HealthDataType.ExerciseSession);

    // Health Connect keeps a workout's energy and distance as records of their own. Without these two the workout is written alone.
    private static readonly HealthPermissionDto[] Permissions = [Workouts, ToWrite(HealthDataType.ActiveCaloriesBurned), ToWrite(HealthDataType.Distance)];

    private readonly DirectoryInfo _folder = Directory.CreateDirectory(Path.Combine(FileSystem.AppDataDirectory, "watch-workouts"));
    private readonly SemaphoreSlim _lock = new(1, 1);

    public async Task<string> AddAsync(string json)
    {
        var workout = JsonSerializer.Deserialize<WorkoutDto>(json)!;
        await _lock.WaitAsync();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(_folder.FullName, $"{workout.Id}.json"), json);
        }
        finally
        {
            _lock.Release();
        }

        return await WriteAsync();
    }

    public async Task<string> AllowAsync()
    {
        await health.RequestPermissions(Permissions);
        return await WriteAsync();
    }

    private async Task<string> WriteAsync()
    {
        var statuses = await health.GetPermissionStatuses([Workouts]);
        if (statuses[0].Status != HealthPermissionStatus.Granted)
        {
            return "The workouts wait until you allow Health Connect";
        }

        await _lock.WaitAsync();
        try
        {
            var written = 0;
            var errors = new List<string>();
            foreach (var file in _folder.EnumerateFiles("*.json"))
            {
                var workout = JsonSerializer.Deserialize<WorkoutDto>(await File.ReadAllTextAsync(file.FullName))!;
                var result = await health.Activity.Write(workout);
                if (result.IsSuccess)
                {
                    file.Delete();
                    written++;
                }
                else
                {
                    errors.Add($", {workout.Title} not written: {result.Error}");
                }
            }

            return $"{written} written to Health Connect{string.Concat(errors)}";
        }
        finally
        {
            _lock.Release();
        }
    }

    private static HealthPermissionDto ToWrite(HealthDataType dataType)
    {
        return new HealthPermissionDto { HealthDataType = dataType, PermissionType = PermissionType.Write };
    }
}
#endif
