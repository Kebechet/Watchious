using Microsoft.Extensions.Localization;
using Watchious.AppIntents;
using Watchious.Health;
using Watchious.Samples.Counter.Resources;

namespace Watchious.Samples.Counter;

/// <summary>What a press of an Apple Watch Ultra's Action button does during a workout (IActionButton).</summary>
public sealed class MarkLap(IHealthService health, IStringLocalizer<Strings> texts) : IAppIntent
{
    public const string Id = "mark_lap";

    public async Task<AppIntentResult> PerformAsync(CancellationToken cancellationToken)
    {
        var active = await health.Activity.GetActive();
        if (active is null)
        {
            throw new AppIntentException(texts["NoWorkout"]);
        }

        var lap = await health.Activity.MarkLap();
        return new AppIntentResult(texts["LapMarked", lap.Number]);
    }
}
