#if ANDROID
using System.Text.Json;
using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Models;
using Kebechet.Types.Health.Models.Metrics;
using Maui.Health.Services;

namespace Watchious.Samples.Phone;

// The workouts that the watch finished, on their way to Health Connect. Only for Android: an Apple Watch's workouts come to the
// iPhone's Health app by themselves. A workout waits in a file until the user has allowed the app to write workouts. The file is
// named after the workout's id, and stays empty afterwards, so that a workout that arrives twice is written once.
public sealed class WatchWorkouts(IHealthService health)
{
    private static readonly HealthPermissionDto Permission = new()
    {
        HealthDataType = HealthDataType.ExerciseSession,
        PermissionType = PermissionType.Write,
    };

    private readonly DirectoryInfo _folder = Directory.CreateDirectory(Path.Combine(FileSystem.AppDataDirectory, "watch-workouts"));
    private readonly SemaphoreSlim _lock = new(1, 1);

    public async Task<string> AddAsync(string json)
    {
        var workout = JsonSerializer.Deserialize<WorkoutDto>(json)!;
        await _lock.WaitAsync();
        try
        {
            var path = Path.Combine(_folder.FullName, $"{workout.Id}.json");
            if (File.Exists(path))
            {
                return $"{workout.Title} arrived again";
            }

            await File.WriteAllTextAsync(path, json);
        }
        finally
        {
            _lock.Release();
        }

        return await WriteAsync();
    }

    public async Task<string> AllowAsync()
    {
        var answer = await health.RequestPermission(Permission);
        return answer.IsSuccess ? await WriteAsync() : $"Not allowed: {answer.Error}";
    }

    private async Task<string> WriteAsync()
    {
        var status = await health.GetPermissionStatuses([Permission]);
        if (status[0].Status != HealthPermissionStatus.Granted)
        {
            return "The workout waits until you allow Health Connect";
        }

        await _lock.WaitAsync();
        try
        {
            var count = 0;
            foreach (var file in _folder.EnumerateFiles("*.json").Where(file => file.Length > 0))
            {
                var workout = JsonSerializer.Deserialize<WorkoutDto>(await File.ReadAllTextAsync(file.FullName))!;
                // Only its log tells when Health Connect refuses the workout, and Write uses neither the workout's id nor, on
                // Android, its energy and distance: https://github.com/Kebechet/Maui.Health/issues/71
                await health.Activity.Write(workout);
                await File.WriteAllTextAsync(file.FullName, "");
                count++;
            }

            return $"{count} written to Health Connect";
        }
        finally
        {
            _lock.Release();
        }
    }
}
#endif
