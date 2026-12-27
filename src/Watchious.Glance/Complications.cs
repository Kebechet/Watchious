using Microsoft.Extensions.DependencyInjection;

namespace Watchious.Glance;

internal sealed class Complications(
    IServiceProvider services, IGlanceSurface surface, IReadOnlyList<ComplicationDeclaration>? declarations, bool updatesAllAtStart = false)
    : GlanceContents(services, surface, services.GetServices<ComplicationRegistration>().Select(registration => registration.Id), updatesAllAtStart),
        IComplications
{
    private readonly Dictionary<string, ComplicationRegistration> _registrations =
        services.GetServices<ComplicationRegistration>().ToDictionary(registration => registration.Id);

    protected override string Noun => "complication";

    protected override string AddMethod => nameof(WatchiousAppBuilderExtensions.AddComplication);

    protected override string ProviderName => nameof(IComplicationProvider);

    protected override IEnumerable<string>? DeclaredIds => declarations?.Select(declaration => declaration.Id);

    protected override IReadOnlyList<string>? TypesOf(string id)
    {
        return ComplicationDeclaration.NamesOfTypes(declarations, id);
    }

    protected override async Task<string> CreateDataAsync(
        string id, IServiceProvider services, string stamp, TimeProvider time, CancellationToken cancellationToken)
    {
        var provider = _registrations[id].CreateProvider(services);
        var entries = await provider.GetEntriesAsync(cancellationToken);
        var types = declarations?.FirstOrDefault(declaration => declaration.Id == id)?.Types ?? [];
        foreach (var entry in entries)
        {
            Check(id, entry, types);
        }

        return ComplicationData.Create(stamp, entries, time.GetUtcNow()).ToJson();
    }

    // A watch face would show nothing, or a wrong ring.
    private static void Check(string id, ComplicationEntry entry, IReadOnlyList<ComplicationType> types)
    {
        if (entry.Value is null && (types.Contains(ComplicationType.RangedValue) || types.Contains(ComplicationType.GoalProgress)))
        {
            throw Mistake("a Value, as the project gives it the type RangedValue or GoalProgress");
        }

        if (!entry.HasIcon && types.Contains(ComplicationType.Icon))
        {
            throw Mistake("an Icon, as the project gives it the type Icon");
        }

        if (entry.Value is not null && !IsRange(entry.Value.Value, entry.From, entry.Through))
        {
            throw Mistake("a Value that is a number, and a Through that is greater than From");
        }

        InvalidOperationException Mistake(string need)
        {
            return new InvalidOperationException($"Each entry of the complication \"{id}\" needs {need}.");
        }
    }
}
