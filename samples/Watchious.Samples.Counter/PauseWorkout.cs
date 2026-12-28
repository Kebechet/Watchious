using Microsoft.Extensions.Localization;
using Watchious.AppIntents;
using Watchious.Health;
using Watchious.Samples.Counter.Resources;

namespace Watchious.Samples.Counter;

/// <summary>What the Action button and the side button of an Apple Watch Ultra do together during a workout.</summary>
public sealed class PauseWorkout(IHealthService health, IStringLocalizer<Strings> texts) : IAppIntent
{
    public const string Id = "pause_workout";

    public async Task<AppIntentResult> PerformAsync(CancellationToken cancellationToken)
    {
        var active = await health.Activity.GetActive();
        if (active is null)
        {
            throw new AppIntentException(texts["NoWorkout"]);
        }

        await health.Activity.Pause();
        return new AppIntentResult();
    }
}
