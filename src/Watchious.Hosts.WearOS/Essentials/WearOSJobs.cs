using System.Collections.Concurrent;
using Android.App;
using Android.App.Job;
using Android.Content;
using Android.OS;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

// The app's work in JobScheduler, whose jobs outlive the process and a restart of the watch.
internal static class WearOSJobs
{
    public const string TaskIdKey = "id";
    public const string TransferKey = "transfer";

    public static JobScheduler GetScheduler(Context context)
    {
        return (JobScheduler)context.GetSystemService(Context.JobSchedulerService)!;
    }

    // Android knows a job by a number, which has to stay the same in every run and version of the app (FNV-1a).
    public static int GetJobId(string name)
    {
        var hash = 2166136261;
        foreach (var character in name)
        {
            hash = (hash ^ character) * 16777619;
        }

        return (int)(hash & int.MaxValue);
    }

    public static JobInfo.Builder CreateJob(Context context, int jobId, PersistableBundle extras)
    {
        using var service = new ComponentName(context, Java.Lang.Class.FromType(typeof(WatchiousJobService)));
        var builder = new JobInfo.Builder(jobId, service);
        builder.SetExtras(extras);
        builder.SetPersisted(true);
        return builder;
    }

    public static void Schedule(Context context, JobInfo.Builder builder, string description)
    {
        if (GetScheduler(context).Schedule(builder.Build()!) != JobScheduler.ResultSuccess)
        {
            throw new InvalidOperationException($"Android didn't take {description}.");
        }
    }
}

[Service(Exported = true, Permission = JobService.PermissionBind)]
internal sealed class WatchiousJobService : JobService
{
    private readonly ConcurrentDictionary<int, CancellationTokenSource> _running = new();

    public override bool OnStartJob(JobParameters? parameters)
    {
        if (parameters is null)
        {
            return false;
        }

        var taskId = parameters.Extras.GetString(WearOSJobs.TaskIdKey);
        var transfer = parameters.Extras.GetString(WearOSJobs.TransferKey);
        if (taskId is not null)
        {
            _ = RunAsync(parameters, async cancellationToken =>
            {
                await WatchiousProcess.RunBackgroundTaskAsync(taskId, cancellationToken);
                return true;
            });
            return true;
        }

        if (transfer is not null)
        {
            var request = BackgroundTransferRequest.FromJson(transfer);
            _ = RunAsync(parameters, cancellationToken => WatchiousProcess.RunBackgroundTransferAsync(request, parameters.Network, cancellationToken));
            return true;
        }

        return false;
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

    // A job that isn't done comes again, after a while that grows each time.
    private async Task RunAsync(JobParameters parameters, Func<CancellationToken, Task<bool>> run)
    {
        // Not disposed, as OnStopJob may be about to cancel it.
        var cancellation = new CancellationTokenSource();
        _running[parameters.JobId] = cancellation;
        var isDone = await run(cancellation.Token);
        var isStopped = !_running.TryRemove(parameters.JobId, out _);
        if (!isStopped)
        {
            JobFinished(parameters, wantsReschedule: !isDone);
        }
    }
}
