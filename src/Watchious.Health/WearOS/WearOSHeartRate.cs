using Android.App;
using Watchious.Essentials;
using Watchious.Health.Native;

namespace Watchious.Health.WearOS;

// Health Services' MeasureClient and PassiveMonitoringClient through the module's Java API (platforms/WearOS/health).
internal sealed class WearOSHeartRate : IHeartRateBackend
{
    private readonly WatchiousHeartRate _heartRate = new(Application.Context);

    public async Task StartAsync(Action<MeasuredHeartRate> received)
    {
        if (!WearOSHealthBackend.IsGranted(WearOSHealthBackend.HeartRatePermission))
        {
            throw new PermissionException("The user hasn't allowed the heart rate. Ask with IHealthService.RequestPermissions and HealthDataType.HeartRate.");
        }

        var support = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _heartRate.IsSupported(new SupportCallback(support));
        var isSupported = await support.Task;
        if (!isSupported)
        {
            throw new FeatureNotSupportedException("This watch measures the heart rate only during a workout.");
        }

        await WearOSHealthBackend.Run(callback => _heartRate.Start(new Listener(received), callback));
    }

    public Task StopAsync()
    {
        return WearOSHealthBackend.Run(_heartRate.Stop);
    }

    public Task StartInBackgroundAsync(Func<IReadOnlyList<MeasuredHeartRate>, Task> received)
    {
        if (!_heartRate.IsBackgroundDeclared)
        {
            throw new InvalidOperationException(
                "To get heart rates in the background (AddHeartRateHandler), the app's project needs <WatchiousHealthInBackground>true</WatchiousHealthInBackground>.");
        }

        var backgroundPermission = WearOSHealthBackend.GetBackgroundPermission();
        var isAllowed = WearOSHealthBackend.IsGranted(WearOSHealthBackend.HeartRatePermission)
            && (backgroundPermission is null || WearOSHealthBackend.IsGranted(backgroundPermission));
        return isAllowed
            ? WearOSHealthBackend.Run(callback => _heartRate.StartInBackground(new BackgroundListener(received), callback))
            : Task.CompletedTask;
    }

    private static List<MeasuredHeartRate> ToSamples(double[] beatsPerMinute, long[] epochMilliseconds, bool isLive)
    {
        return [.. beatsPerMinute.Zip(
            epochMilliseconds,
            (value, time) => new MeasuredHeartRate(value, DateTimeOffset.FromUnixTimeMilliseconds(time), isLive))];
    }

    private sealed class Listener(Action<MeasuredHeartRate> received) : Java.Lang.Object, WatchiousHeartRate.IListener
    {
        public void OnHeartRates(double[] beatsPerMinute, long[] epochMilliseconds)
        {
            foreach (var sample in ToSamples(beatsPerMinute, epochMilliseconds, isLive: true))
            {
                received(sample);
            }
        }
    }

    private sealed class BackgroundListener(Func<IReadOnlyList<MeasuredHeartRate>, Task> received)
        : Java.Lang.Object, WatchiousHeartRate.IBackgroundListener
    {
        public void OnHeartRates(double[] beatsPerMinute, long[] epochMilliseconds, Java.Lang.IRunnable onHandled)
        {
            _ = HandleAsync(ToSamples(beatsPerMinute, epochMilliseconds, isLive: false), onHandled);
        }

        private async Task HandleAsync(List<MeasuredHeartRate> samples, Java.Lang.IRunnable onHandled)
        {
            try
            {
                await received(samples);
            }
            finally
            {
                onHandled.Run();
            }
        }
    }

    private sealed class SupportCallback(TaskCompletionSource<bool> result) : Java.Lang.Object, WatchiousHeartRate.ISupportCallback
    {
        public void OnResult(bool isSupported, string? error)
        {
            if (error is null)
            {
                result.TrySetResult(isSupported);
                return;
            }

            result.TrySetException(new InvalidOperationException(error));
        }
    }
}
