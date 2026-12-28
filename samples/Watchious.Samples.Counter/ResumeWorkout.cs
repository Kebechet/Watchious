using Microsoft.Extensions.Localization;
using Watchious.AppIntents;
using Watchious.Health;
using Watchious.Samples.Counter.Resources;

namespace Watchious.Samples.Counter;

/// <summary>The same two buttons as for PauseWorkout, once the workout is paused.</summary>
public sealed class ResumeWorkout(IHealthService health, IStringLocalizer<Strings> texts) : IAppIntent
{
    public const string Id = "resume_workout";

    public async Task<AppIntentResult> PerformAsync(CancellationToken cancellationToken)
    {
        var active = await health.Activity.GetActive();
        if (active is null)
        {
            throw new AppIntentException(texts["NoWorkout"]);
        }

        await health.Activity.Resume();
        return new AppIntentResult();
    }
}
