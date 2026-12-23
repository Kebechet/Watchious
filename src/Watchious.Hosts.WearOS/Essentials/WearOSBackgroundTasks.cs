using Android.App.Job;
using Android.Content;
using Android.OS;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

// One job of JobScheduler per background task.
internal sealed class WearOSBackgroundTasks(Context context, BackgroundTaskRegistry registry) : IBackgroundTasks
{
    private const string RequestKey = "request";

    public bool IsSupported => true;

    public void Schedule(BackgroundTaskRequest request)
    {
        registry.ThrowIfInvalid(request);
        var jobId = GetJobId(request.Id);
        var description = request.ToString();
        if (request.Repeats && WearOSJobs.GetScheduler(context).GetPendingJob(jobId)?.Extras.GetString(RequestKey) == description)
        {
            return;
        }

        using var extras = new PersistableBundle();
        extras.PutString(WearOSJobs.TaskIdKey, request.Id);
        extras.PutString(RequestKey, description);
        using var builder = WearOSJobs.CreateJob(context, jobId, extras);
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

        WearOSJobs.Schedule(context, builder, $"the background task '{request.Id}'");
    }

    public void Cancel(string id)
    {
        WearOSJobs.GetScheduler(context).Cancel(GetJobId(id));
    }

    private static int GetJobId(string id)
    {
        return WearOSJobs.GetJobId("watchious:" + id);
    }
}
