using Microsoft.Extensions.Localization;
using Watchious.AppIntents;
using Watchious.Samples.Counter.Resources;

namespace Watchious.Samples.Counter;

/// <summary>"Add a tap in Watchious Counter", also while the app is closed. Its names are in the app's project.</summary>
public sealed class AddTap(Taps taps, IStringLocalizer<Strings> texts) : IAppIntent
{
    public const string Id = "add_tap";

    public async Task<AppIntentResult> PerformAsync(CancellationToken cancellationToken)
    {
        var count = await taps.AddAsync();
        return new AppIntentResult(texts["TapsOfGoal", count, Taps.Goal]);
    }
}
