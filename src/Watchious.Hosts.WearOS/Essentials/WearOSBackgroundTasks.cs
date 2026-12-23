using System.Collections.Concurrent;
using Android.App;
using Android.App.Job;
using Android.Content;
using Android.OS;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

// One job of JobScheduler per background task. The jobs outlive the process and a restart of the watch.
internal sealed class WearOSBackgroundTasks(Context context, BackgroundTaskRegistry registry) : IBackgroundTasks
{
    public const string IdKey = "id";
    private const string RequestKey = "request";

    private readonly JobScheduler _jobs = (JobScheduler)context.GetSystemService(Context.JobSchedulerService)!;

    public bool IsSupported => true;

    public void Schedule(BackgroundTaskRequest request)
    {
        registry.ThrowIfInvalid(request);
        var jobId = GetJobId(request.Id);
        var description = request.ToString();
        if (request.Repeats && _jobs.GetPendingJob(jobId)?.Extras.GetString(RequestKey) == description)
        {
            return;
        }

        using var extras = new PersistableBundle();
        extras.PutString(IdKey, request.Id);
        extras.PutString(RequestKey, description);
        using var service = new ComponentName(context, Java.Lang.Class.FromType(typeof(WatchiousJobService)));
        using var builder = new JobInfo.Builder(jobId, service);
        builder.SetExtras(extras);
        builder.SetPersisted(true);
        builder.SetRequiresCharging(request.RequiresCharging);
        builder.SetRequiredNetworkType(request.RequiresNetwork ? NetworkType.Any : NetworkType.None);
        var milliseconds = (long)request.After.TotalMilliseconds;
        if (request.Repeats)
        {
            builder.SetPeriodic(milliseconds);
        }
        else
        {
            builder.SetMinimumLatency(milliseconds);
        }

        if (_jobs.Schedule(builder.Build()!) != JobScheduler.ResultSuccess)
        {
            throw new InvalidOperationException($"Android didn't take the background task '{request.Id}'.");
        }
    }

    public void Cancel(string id)
    {
        _jobs.Cancel(GetJobId(id));
    }

    // Android knows a job by a number, which has to stay the same in every run and version of the app (FNV-1a).
    private static int GetJobId(string id)
    {
        var hash = 2166136261;
        foreach (var character in "watchious:" + id)
        {
            hash = (hash ^ character) * 16777619;
        }

        return (int)(hash & int.MaxValue);
    }
}

[Service(Exported = true, Permission = JobService.PermissionBind)]
internal sealed class WatchiousJobService : JobService
{
    private readonly ConcurrentDictionary<int, CancellationTokenSource> _running = new();

    public override bool OnStartJob(JobParameters? parameters)
    {
        var id = parameters?.Extras.GetString(WearOSBackgroundTasks.IdKey);
        if (parameters is null || id is null)
        {
            return false;
        }

        // Not disposed, as OnStopJob may be about to cancel it.
        var cancellation = new CancellationTokenSource();
        _running[parameters.JobId] = cancellation;
        _ = RunAsync(parameters, id, cancellation);
        return true;
    }

    // Android wants the job to end, such as when it took too long or its network is gone. True has it come again.
    public override bool OnStopJob(JobParameters? parameters)
    {
        if (parameters is not null && _running.TryRemove(parameters.JobId, out var cancellation))
        {
            cancellation.Cancel();
        }

        return true;
    }

    private async Task RunAsync(JobParameters parameters, string id, CancellationTokenSource cancellation)
    {
        await WatchiousProcess.RunBackgroundTaskAsync(id, cancellation.Token);
        var isStopped = !_running.TryRemove(parameters.JobId, out _);
        if (!isStopped)
        {
            JobFinished(parameters, wantsReschedule: false);
        }
    }
}
