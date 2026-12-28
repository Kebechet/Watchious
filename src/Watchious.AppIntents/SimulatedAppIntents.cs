using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.AppIntents;

// The page of the preview or of live mode, with a button for each of them. A Wear OS watch has none.
internal sealed class SimulatedAppIntents(IServiceProvider services, ISimulatedShortcuts shortcuts) : IAppIntentSystem
{
    public void Start(Func<string, CancellationToken, Task<AppIntentAnswer>> perform)
    {
        if (!services.GetRequiredService<ISimulatedWatch>().IsAppleWatch)
        {
            return;
        }

        var ids = services.GetServices<AppIntentRegistration>().Select(registration => registration.Id);
        shortcuts.Show([.. ids], async id =>
        {
            var answer = await perform(id, CancellationToken.None);
            return new SimulatedShortcutAnswer(answer.Dialog, answer.Route, answer.Error);
        });
    }

    public Task<string?> SetNextActionAsync(string id)
    {
        if (services.GetRequiredService<ISimulatedWatch>().IsAppleWatch)
        {
            services.GetRequiredService<ILogger<SimulatedAppIntents>>().LogInformation("The Action button of an Apple Watch Ultra does {AppIntent} next", id);
        }

        return Task.FromResult<string?>(null);
    }
}
