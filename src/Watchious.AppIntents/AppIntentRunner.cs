using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.AppIntents;

// Runs the app's intents when the watch asks for one. It starts with the app's services, which the watch does also for an intent of an app
// that is closed.
internal sealed class AppIntentRunner(
    IServiceProvider services, IReadOnlyList<AppIntentDeclaration>? declarations, IAppIntentSystem? system) : IHostedService, IActionButton
{
    private readonly Dictionary<string, AppIntentRegistration> _registrations =
        services.GetServices<AppIntentRegistration>().ToDictionary(registration => registration.Id);

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var missing = declarations?.FirstOrDefault(declaration => !_registrations.ContainsKey(declaration.Id));
        if (missing is not null)
        {
            throw new InvalidOperationException(
                $"The app's project has the app intent \"{missing.Id}\", but the app doesn't say what it does. Call builder.AddAppIntent<...>(\"{missing.Id}\").");
        }

        system?.Start(PerformAsync);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    public async Task SetNextActionAsync(string appIntentId, CancellationToken cancellationToken)
    {
        if (!_registrations.ContainsKey(appIntentId))
        {
            throw new ArgumentException($"The app has no app intent \"{appIntentId}\". Call builder.AddAppIntent<...>(\"{appIntentId}\").", nameof(appIntentId));
        }

        if (declarations?.Any(declaration => declaration.StartsWorkout) == false)
        {
            throw new InvalidOperationException(
                "The Action button starts no workout of the app. Give the <WatchiousAppIntent> that starts one ActionButton=\"StartWorkout\".");
        }

        if (system is null)
        {
            return;
        }

        var error = await system.SetNextActionAsync(appIntentId).WaitAsync(cancellationToken);
        if (error is not null)
        {
            services.GetRequiredService<ILogger<AppIntentRunner>>().LogWarning("The Action button can't do {AppIntent} next: {Error}", appIntentId, error);
        }
    }

    public async Task<AppIntentAnswer> PerformAsync(string id, CancellationToken cancellationToken)
    {
        try
        {
            // The watch asks on its main thread, which draws the pages.
            var result = await Task.Run(() => RunAsync(id, cancellationToken), cancellationToken);
            return new AppIntentAnswer(result.Dialog, result.Route);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new AppIntentAnswer(IsCancelled: true);
        }
        catch (AppIntentException exception)
        {
            return new AppIntentAnswer(Error: exception.Message);
        }
        catch (Exception exception)
        {
            services.GetRequiredService<WatchEvents>().ReportFailure($"the app intent {id}", exception);
            return new AppIntentAnswer(Error: services.GetRequiredService<WatchiousTexts>().Error);
        }
    }

    private async Task<AppIntentResult> RunAsync(string id, CancellationToken cancellationToken)
    {
        if (!_registrations.TryGetValue(id, out var registration))
        {
            throw new InvalidOperationException($"The app has no app intent \"{id}\". Call builder.AddAppIntent<...>(\"{id}\").");
        }

        await using var scope = services.CreateAsyncScope();
        var result = await registration.Create(scope.ServiceProvider).PerformAsync(cancellationToken);
        var opensApp = declarations?.FirstOrDefault(declaration => declaration.Id == id)?.OpensApp ?? true;
        if (result.Route is not null && !opensApp)
        {
            throw new InvalidOperationException(
                $"The app intent \"{id}\" wants to open the page {result.Route}, and doesn't open the app. Give its <WatchiousAppIntent> OpensApp=\"true\".");
        }

        return result;
    }
}
