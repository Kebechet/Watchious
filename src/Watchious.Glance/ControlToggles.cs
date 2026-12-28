using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Watchious.Essentials;

namespace Watchious.Glance;

internal sealed class ControlToggles(
    IServiceProvider services, IControlSurface surface, IReadOnlyList<string>? declaredIds, bool updatesAllAtStart = false)
    : GlanceContents(services, surface, services.GetServices<ControlToggleRegistration>().Select(registration => registration.Id), updatesAllAtStart),
        IControlToggles
{
    private readonly IServiceProvider _services = services;
    private readonly Dictionary<string, ControlToggleRegistration> _registrations =
        services.GetServices<ControlToggleRegistration>().ToDictionary(registration => registration.Id);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _taps = new();

    // The ids of the project's <WatchiousControlWidget IsToggle="true"> items. The watch knows its controls without starting the app, so they
    // are in the build.
    public static IReadOnlyList<string>? AllOfTheProject { get; } =
        (AppContext.GetData("Watchious.ControlToggles") as string)?.Split(',', StringSplitOptions.RemoveEmptyEntries);

    protected override string Noun => "toggle";

    protected override string AddMethod => nameof(WatchiousAppBuilderExtensions.AddControlToggle);

    protected override string ProviderName => nameof(IControlToggle);

    protected override IEnumerable<string>? DeclaredIds => declaredIds;

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await base.StartAsync(cancellationToken);
        surface.Listen(SetAsync);
    }

    protected override async Task<string> CreateDataAsync(
        string id, IServiceProvider services, string stamp, TimeProvider time, CancellationToken cancellationToken)
    {
        var isOn = await _registrations[id].CreateToggle(services).GetIsOnAsync(cancellationToken);
        return new ControlToggleData(stamp, isOn).ToJson();
    }

    // A tap. The watch comes on its main thread, which draws the pages.
    private async Task SetAsync(string id, bool isOn)
    {
        var events = _services.GetRequiredService<WatchEvents>();
        // In the order of the taps, so that the last one has the last word.
        var turn = _taps.GetOrAdd(id, _ => new SemaphoreSlim(1, 1));
        await turn.WaitAsync();
        try
        {
            await Task.Run(async () =>
            {
                await events.RunAsync(() => SetIsOnAsync(id, isOn), $"{ProviderName} of {id}");
                // After a failure too: the watch already shows what the user wanted.
                await events.RunAsync(() => UpdateAsync(id, Stopping), $"{ProviderName} of {id}");
            });
        }
        finally
        {
            turn.Release();
        }
    }

    private async Task SetIsOnAsync(string id, bool isOn)
    {
        if (_registrations.TryGetValue(id, out var registration))
        {
            await using var scope = _services.CreateAsyncScope();
            await registration.CreateToggle(scope.ServiceProvider).SetIsOnAsync(isOn, Stopping);
        }
    }
}
