using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Models;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;
using Watchious.Health;

namespace Breathing;

// What a session needs from the watch while it runs: the heart rate, and that the app goes on when the user does nothing.
public sealed class SessionWatch(
    IHealthService health, IDeviceInfo deviceInfo, IDeviceDisplay deviceDisplay, ILogger<SessionWatch> logger) : IDisposable
{
    private volatile HeartRateReading? _reading;
    private Task _last = Task.CompletedTask;
    private bool _isWorkoutRunning;
    private bool _keepsScreenOn;

    // On any thread.
    public event EventHandler? HeartRateChanged;

    // In beats per minute. Null until the first one comes, and in a session without it.
    public double? HeartRate => _reading?.HeartRate.BeatsPerMinute;

    // An Apple Watch measures the heart rate live only during a workout, so a session is one there.
    private bool NeedsWorkout => deviceInfo.Platform == WatchPlatform.watchOS;

    public async Task AskForHeartRateAsync()
    {
        List<HealthPermissionDto> permissions = [new() { HealthDataType = HealthDataType.HeartRate, PermissionType = PermissionType.Read }];
        if (NeedsWorkout)
        {
            permissions.Add(new() { HealthDataType = HealthDataType.ExerciseSession, PermissionType = PermissionType.Write });
        }

        var result = await health.RequestPermissions(permissions);
        if (result.ErrorException is not null)
        {
            logger.LogWarning(result.ErrorException, "The watch couldn't ask for the heart rate.");
        }
    }

    public Task StartAsync()
    {
        _last = AfterAsync(_last, StartNowAsync);
        return _last;
    }

    public Task StopAsync()
    {
        _last = AfterAsync(_last, StopNowAsync);
        return _last;
    }

    public void Dispose()
    {
        health.HeartRate.HeartRateReceived -= OnHeartRateReceived;
    }

    // One after the other: the user may leave a session while the watch still starts it. Who started the one before hears of its errors.
    private static async Task AfterAsync(Task previous, Func<Task> action)
    {
        await previous.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
        await action();
    }

    private async Task StartNowAsync()
    {
        _isWorkoutRunning = NeedsWorkout && await TryStartWorkoutAsync();
        // A workout keeps the app running with the wrist down by itself.
        _keepsScreenOn = !_isWorkoutRunning && TryKeepScreenOn(true);
        health.HeartRate.HeartRateReceived += OnHeartRateReceived;
        try
        {
            await health.HeartRate.Start();
        }
        catch (Exception exception) when (exception is PermissionException or FeatureNotSupportedException)
        {
            logger.LogInformation("The session runs without the heart rate: {Reason}", exception.Message);
        }
    }

    private async Task StopNowAsync()
    {
        if (_keepsScreenOn)
        {
            _keepsScreenOn = false;
            TryKeepScreenOn(false);
        }

        health.HeartRate.HeartRateReceived -= OnHeartRateReceived;
        _reading = null;
        await health.HeartRate.Stop();
        if (_isWorkoutRunning)
        {
            _isWorkoutRunning = false;
            await health.Activity.End();
        }
    }

    // Breathing is no workout to the user, so neither Health nor Fitness shows one afterwards.
    private async Task<bool> TryStartWorkoutAsync()
    {
        try
        {
            await health.Activity.Start(ActivityType.MindAndBody, options: new WorkoutOptions { SaveInHealth = false });
            return true;
        }
        catch (WorkoutStartException exception)
        {
            logger.LogInformation("The session runs without a workout: {Reason}", exception.Message);
            return false;
        }
    }

    // On watchOS this keeps the app running with the wrist down, in the mindfulness session Info.plist declares; on Wear OS
    // it keeps the screen on. Where it isn't available, the session still runs while the app is open.
    private bool TryKeepScreenOn(bool isOn)
    {
        try
        {
            deviceDisplay.KeepScreenOn = isOn;
            return isOn;
        }
        catch (FeatureNotSupportedException)
        {
            return false;
        }
    }

    private void OnHeartRateReceived(object? sender, HeartRateReading reading)
    {
        // Without a workout an Apple Watch gives one that it recorded minutes ago.
        if (reading.IsLive)
        {
            _reading = reading;
            HeartRateChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
