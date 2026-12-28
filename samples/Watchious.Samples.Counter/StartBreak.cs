using Microsoft.Extensions.Localization;
using Watchious.AppIntents;
using Watchious.Samples.Counter.Resources;

namespace Watchious.Samples.Counter;

/// <summary>"Start a break in Watchious Counter": a break of five minutes, which the watch face shows.</summary>
public sealed class StartBreak(Breaks breaks, TimeProvider time, IStringLocalizer<Strings> texts) : IAppIntent
{
    public const string Id = "start_break";
    private const int Minutes = 5;

    public async Task<AppIntentResult> PerformAsync(CancellationToken cancellationToken)
    {
        await breaks.SetEndAsync(time.GetUtcNow().AddMinutes(Minutes));
        return new AppIntentResult(texts["BreakStarted", Minutes]);
    }
}
