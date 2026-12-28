using Kebechet.Types.Health.Enums;
using Microsoft.Extensions.Localization;
using Watchious.AppIntents;
using Watchious.Health;
using Watchious.Samples.Counter.Resources;

namespace Watchious.Samples.Counter;

/// <summary>"Start a run in Watchious Counter": opens the app, which records the run on its Workout page.</summary>
public sealed class StartRun(IHealthService health, IActionButton actionButton, IStringLocalizer<Strings> texts) : IAppIntent
{
    public const string Id = "start_run";

    public async Task<AppIntentResult> PerformAsync(CancellationToken cancellationToken)
    {
        var active = await health.Activity.GetActive();
        if (active is null)
        {
            await StartAsync();
        }

        return new AppIntentResult(texts["RunStarted"]) { Route = Routes.Workout() };
    }

    private async Task StartAsync()
    {
        try
        {
            // The app is on the screen by now, so the watch can ask the user.
            await health.RequestPermissions(WorkoutPage.Permissions);
            await health.Activity.Start(ActivityType.Running, "Running", WorkoutOptions.Default);
            await actionButton.SetNextActionAsync(MarkLap.Id);
        }
        catch (WorkoutStartException exception)
        {
            throw new AppIntentException(texts["RunNotStarted"], exception);
        }
    }
}
