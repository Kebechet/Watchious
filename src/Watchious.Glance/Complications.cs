using System.Collections.Frozen;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Watchious.Essentials;

namespace Watchious.Glance;

internal sealed class Complications : IComplications, IHostedService, IDisposable
{
    private readonly IServiceProvider _services;
    private readonly IComplicationSurface _surface;
    private readonly IReadOnlyList<ComplicationDeclaration>? _declarations;
    private readonly bool _updatesAllAtStart;
    private readonly FrozenDictionary<string, Complication> _complications;
    private readonly CancellationTokenSource _stopping = new();

    public Complications(
        IServiceProvider services, IComplicationSurface surface, IReadOnlyList<ComplicationDeclaration>? declarations, bool updatesAllAtStart = false)
    {
        _services = services;
        _surface = surface;
        _declarations = declarations;
        _updatesAllAtStart = updatesAllAtStart;
        _complications = services.GetServices<ComplicationRegistration>().ToFrozenDictionary(
            registration => registration.Id,
            registration => new Complication(registration, declarations?.FirstOrDefault(declaration => declaration.Id == registration.Id)));
    }

    private TimeProvider Time => _services.GetService<TimeProvider>() ?? TimeProvider.System;

    // The provider's texts are in the app's language, and another version of the app may show something else.
    private string Stamp
    {
        get
        {
            var app = _services.GetRequiredService<IAppInfo>();
            return $"{app.VersionString} ({app.BuildString}) {CultureInfo.CurrentUICulture.Name}";
        }
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var missing = _declarations?.FirstOrDefault(declaration => !_complications.ContainsKey(declaration.Id));
        if (missing is not null)
        {
            throw new InvalidOperationException(
                $"The app's project has the complication \"{missing.Id}\", but the app doesn't say what it shows. Call builder.AddComplication<...>(\"{missing.Id}\").");
        }

        var events = _services.GetRequiredService<WatchEvents>();
        var stamp = Stamp;
        foreach (var id in _complications.Keys.Where(id => _updatesAllAtStart || ReadStamp(id) != stamp))
        {
            // The app's start doesn't wait for them, and nobody but the app's error path hears of a provider that fails.
            _ = Task.Run(() => events.RunAsync(() => UpdateAsync(id, _stopping.Token), $"{nameof(IComplicationProvider)} of {id}"), CancellationToken.None);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _stopping.Cancel();
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _stopping.Cancel();
    }

    public async Task UpdateAsync(string id, CancellationToken cancellationToken)
    {
        if (!_complications.TryGetValue(id, out var complication))
        {
            throw new ArgumentException($"The app has no complication \"{id}\". Call builder.AddComplication<...>(\"{id}\").", nameof(id));
        }

        // One after the other, so that the last one asked has the last word.
        await complication.Turn.WaitAsync(cancellationToken);
        try
        {
            await using var scope = _services.CreateAsyncScope();
            var provider = complication.Registration.CreateProvider(scope.ServiceProvider);
            var entries = await provider.GetEntriesAsync(cancellationToken);
            foreach (var entry in entries)
            {
                complication.Check(entry);
            }

            _surface.Show(id, ComplicationData.Create(Stamp, entries, Time.GetUtcNow()).ToJson());
        }
        finally
        {
            complication.Turn.Release();
        }
    }

    public Task UpdateAllAsync(CancellationToken cancellationToken)
    {
        return Task.WhenAll(_complications.Keys.Select(id => UpdateAsync(id, cancellationToken)));
    }

    private string? ReadStamp(string id)
    {
        try
        {
            return ComplicationData.Read(_surface.Read(id))?.Stamp;
        }
        catch (JsonException)
        {
            // Another version's form.
            return null;
        }
    }

    private sealed class Complication(ComplicationRegistration registration, ComplicationDeclaration? declaration)
    {
        public ComplicationRegistration Registration => registration;

        public SemaphoreSlim Turn { get; } = new(1, 1);

        // A watch face would show nothing, or a wrong ring.
        public void Check(ComplicationEntry entry)
        {
            var types = declaration?.Types ?? [];
            if (entry.Value is null && (types.Contains(ComplicationType.RangedValue) || types.Contains(ComplicationType.GoalProgress)))
            {
                throw Mistake("a Value, as the project gives it the type RangedValue or GoalProgress");
            }

            if (!entry.HasIcon && types.Contains(ComplicationType.Icon))
            {
                throw Mistake("an Icon, as the project gives it the type Icon");
            }

            if (entry.Value is not null
                && !(double.IsFinite(entry.Value.Value) && double.IsFinite(entry.From) && double.IsFinite(entry.Through) && entry.From < entry.Through))
            {
                throw Mistake("a Value that is a number, and a Through that is greater than From");
            }
        }

        private InvalidOperationException Mistake(string need)
        {
            return new InvalidOperationException($"Each entry of the complication \"{registration.Id}\" needs {need}.");
        }
    }
}
