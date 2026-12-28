using Watchious.Essentials;

namespace Watchious.ActivityRecognition;

// What each platform implements under ActivityRecognitionService.
internal interface IActivityBackend
{
    bool IsSupported { get; }

    // The activities come on any thread, also the same one again.
    Task StartAsync(Action<RecognizedActivity> received);

    void Stop();
}

internal sealed class ActivityRecognitionService(IActivityBackend backend, IPermissions permissions, WatchEvents events) : IActivityRecognition, IDisposable
{
    private readonly Lock _lock = new();
    private RecognizedActivity? _latest;

    public event EventHandler<RecognizedActivity>? ActivityChanged;

    public bool IsSupported => backend.IsSupported;

    public bool IsMonitoring { get; private set; }

    public async Task StartAsync()
    {
        if (!IsSupported)
        {
            throw new FeatureNotSupportedException("This watch doesn't tell apps what its user is doing.");
        }

        ThrowIfMonitoring();
        await permissions.EnsureAllowedAsync<Permissions.Motion>(
            "The user didn't allow the app to know the activity. The user can allow it in the watch's settings.");
        lock (_lock)
        {
            ThrowIfMonitoring();
            IsMonitoring = true;
            _latest = null;
        }

        try
        {
            await backend.StartAsync(OnActivity);
        }
        catch
        {
            Stop();
            throw;
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            if (!IsMonitoring)
            {
                return;
            }

            IsMonitoring = false;
        }

        backend.Stop();
    }

    public void Dispose()
    {
        Stop();
    }

    private void ThrowIfMonitoring()
    {
        if (IsMonitoring)
        {
            throw new InvalidOperationException("The activity recognition is already monitoring; call Stop first.");
        }
    }

    private void OnActivity(RecognizedActivity activity)
    {
        lock (_lock)
        {
            if (!IsMonitoring || activity.Activity == _latest?.Activity && activity.Confidence == _latest.Confidence)
            {
                return;
            }

            // The watch is only surer, or less sure, of what the user does already.
            activity = activity.Activity == _latest?.Activity ? activity with { Since = _latest.Since } : activity;
            _latest = activity;
        }

        events.Raise(ActivityChanged, this, activity);
    }
}

// Where nothing can tell the activity, such as in a console app that uses the app's services.
internal sealed class UnavailableActivities : IActivityBackend
{
    public bool IsSupported => false;

    public Task StartAsync(Action<RecognizedActivity> received)
    {
        return Task.CompletedTask;
    }

    public void Stop()
    {
    }
}
