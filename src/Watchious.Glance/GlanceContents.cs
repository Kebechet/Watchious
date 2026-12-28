using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Watchious.Essentials;

namespace Watchious.Glance;

// What the app's complications, its cards and its toggles have in common: a class of the app says what each of them shows, when the app
// starts and when it asks for it, and the watch keeps it.
internal abstract class GlanceContents : IHostedService, IInspectedGlance, IDisposable
{
    private readonly IServiceProvider _services;
    private readonly IGlanceSurface _surface;
    private readonly bool _updatesAllAtStart;
    private readonly Dictionary<string, SemaphoreSlim> _turns;
    private readonly CancellationTokenSource _stopping = new();

    protected GlanceContents(IServiceProvider services, IGlanceSurface surface, IEnumerable<string> ids, bool updatesAllAtStart)
    {
        _services = services;
        _surface = surface;
        _updatesAllAtStart = updatesAllAtStart;
        _turns = ids.ToDictionary(id => id, _ => new SemaphoreSlim(1, 1));
    }

    public Action<InspectedGlance>? Listener { get; set; }

    // For a message, such as complication and AddComplication.
    protected abstract string Noun { get; }

    protected abstract string AddMethod { get; }

    protected abstract string ProviderName { get; }

    // Those of the app's project. Null where nothing was built with it, as in a test.
    protected abstract IEnumerable<string>? DeclaredIds { get; }

    protected CancellationToken Stopping => _stopping.Token;

    // The provider's texts are in the app's language, and another version of the app may show something else.
    private string Stamp
    {
        get
        {
            var app = _services.GetRequiredService<IAppInfo>();
            return $"{app.VersionString} ({app.BuildString}) {CultureInfo.CurrentUICulture.Name}";
        }
    }

    public virtual Task StartAsync(CancellationToken cancellationToken)
    {
        var missing = DeclaredIds?.FirstOrDefault(id => !_turns.ContainsKey(id));
        if (missing is not null)
        {
            throw new InvalidOperationException(
                $"The app's project has the {Noun} \"{missing}\", but the app doesn't say what it shows. Call builder.{AddMethod}<...>(\"{missing}\").");
        }

        var stamp = Stamp;
        UpdateInBackground(_turns.Keys.Where(id => _updatesAllAtStart || GlanceStamp.Read(_surface.Read(id)) != stamp));
        GlanceHotReload.CodeChanged += OnCodeChanged;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _stopping.Cancel();
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        GlanceHotReload.CodeChanged -= OnCodeChanged;
        _stopping.Cancel();
    }

    public async Task UpdateAsync(string id, CancellationToken cancellationToken)
    {
        if (!_turns.TryGetValue(id, out var turn))
        {
            throw new ArgumentException($"The app has no {Noun} \"{id}\". Call builder.{AddMethod}<...>(\"{id}\").", nameof(id));
        }

        // One after the other, so that the last one asked has the last word.
        await turn.WaitAsync(cancellationToken);
        try
        {
            await using var scope = _services.CreateAsyncScope();
            var time = _services.GetService<TimeProvider>() ?? TimeProvider.System;
            var data = await CreateDataAsync(id, scope.ServiceProvider, Stamp, time, cancellationToken);
            _surface.Show(id, data);
            Listener?.Invoke(Inspect(id, data));
        }
        finally
        {
            turn.Release();
        }
    }

    public IReadOnlyList<InspectedGlance> Read()
    {
        return [.. _turns.Keys.Select(id => (Id: id, Data: _surface.Read(id))).Where(shown => shown.Data is not null).Select(shown => Inspect(shown.Id, shown.Data!))];
    }

    public Task UpdateAllAsync(CancellationToken cancellationToken)
    {
        return Task.WhenAll(_turns.Keys.Select(id => UpdateAsync(id, cancellationToken)));
    }

    // A complication's types; null for a card.
    protected virtual IReadOnlyList<string>? TypesOf(string id)
    {
        return null;
    }

    private void OnCodeChanged()
    {
        UpdateInBackground(_turns.Keys);
    }

    // The app's start doesn't wait for them, and nobody but the app's error path hears of a provider that fails.
    private void UpdateInBackground(IEnumerable<string> ids)
    {
        var events = _services.GetRequiredService<WatchEvents>();
        foreach (var id in ids)
        {
            _ = Task.Run(() => events.RunAsync(() => UpdateUntilTheEndAsync(id), $"{ProviderName} of {id}"), CancellationToken.None);
        }
    }

    // An app that ends takes its services away from an update that is still running, which is no mistake of the app's class.
    private async Task UpdateUntilTheEndAsync(string id)
    {
        try
        {
            await UpdateAsync(id, _stopping.Token);
        }
        catch (Exception) when (_stopping.IsCancellationRequested)
        {
        }
    }

    private InspectedGlance Inspect(string id, string data)
    {
        return new InspectedGlance(id, TypesOf(id), data);
    }

    // Asks the app's class, and checks its answer.
    protected abstract Task<string> CreateDataAsync(string id, IServiceProvider services, string stamp, TimeProvider time, CancellationToken cancellationToken);

    protected static bool IsRange(double value, double from, double through)
    {
        return double.IsFinite(value) && double.IsFinite(from) && double.IsFinite(through) && from < through;
    }
}
