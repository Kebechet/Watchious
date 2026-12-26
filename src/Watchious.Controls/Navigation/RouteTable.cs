using System.Diagnostics.CodeAnalysis;
using Watchious.Hosting;

namespace Watchious.Navigation;

// The routes of the app's pages. Read again once Hot Reload has changed the app's code: a page can be new, or have another route.
internal sealed class RouteTable(Func<IEnumerable<PageRoute>> readRoutes)
{
    private readonly Lock _lock = new();
    private volatile Snapshot? _snapshot;

    // More specific ones first: literal segments before parameters, constrained parameters before unconstrained ones, a route
    // without an optional parameter before one with it.
    public IReadOnlyList<PageRoute> Routes
    {
        get
        {
            var changes = HotReload.Changes;
            if (IsCurrent(_snapshot, changes))
            {
                return _snapshot.Routes;
            }

            lock (_lock)
            {
                if (!IsCurrent(_snapshot, changes))
                {
                    _snapshot = new Snapshot(changes, [.. readRoutes().OrderByDescending(route => route.Template.Precedence)]);
                }

                return _snapshot.Routes;
            }
        }
    }

    private static bool IsCurrent([NotNullWhen(true)] Snapshot? snapshot, int changes)
    {
        return snapshot is not null && snapshot.Changes >= changes;
    }

    private sealed record Snapshot(int Changes, IReadOnlyList<PageRoute> Routes);
}
