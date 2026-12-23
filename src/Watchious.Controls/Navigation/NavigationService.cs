using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;

namespace Watchious.Navigation;

internal sealed class NavigationEntry(
    long id,
    string route,
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type pageType,
    IReadOnlyDictionary<string, object?> parameters)
{
    public long Id { get; } = id;

    public string Route { get; } = route;

    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
    public Type PageType { get; } = pageType;

    public IReadOnlyDictionary<string, object?> Parameters { get; } = parameters;
}

internal sealed class NavigationService : INavigation
{
    private static readonly Dictionary<string, object?> NoParameters = [];

    private readonly List<PageRoute> _routes;
    private readonly List<NavigationEntry> _entries = [];
    private long _lastEntryId;
    // The renderer's once the app is on a host. Without one, the stack changes all the same, and the next host shows it.
    private Dispatcher _dispatcher = Dispatcher.CreateDefault();

    public NavigationService(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type rootPageType,
        IEnumerable<PageRoute> routes)
    {
        // More specific routes first: literal segments before parameters, constrained parameters before
        // unconstrained ones, a route without an optional parameter before one with it.
        _routes = [.. routes.OrderByDescending(route => route.Template.Precedence)];
        var rootRoute = _routes.FirstOrDefault(route => route.PageType == rootPageType && !route.Template.HasParameters);
        _entries.Add(new NavigationEntry(++_lastEntryId, rootRoute?.Template.Template ?? "/", rootPageType, NoParameters));
    }

    // Raised on the renderer's dispatcher after the stack changed.
    public event Action? Changed;

    // Lets a test check that every subscriber unsubscribed when it was disposed.
    public bool HasChangedSubscribers => Changed is not null;

    public IReadOnlyList<NavigationEntry> Entries => _entries;

    public IReadOnlyList<string> Stack => [.. _entries.Select(entry => entry.Route)];

    public bool CanGoBack => _entries.Count > 1;

    public void Start(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
    }

    public bool HasPage(string route)
    {
        return _routes.Any(pageRoute => pageRoute.Template.TryMatch(route, out _));
    }

    public Task GoToAsync(string route)
    {
        var page = FindPage(route) ?? throw NoPage(route);
        return ChangeAsync(() => _entries.Add(page));
    }

    // The page on top of the root page, in one change. A page that is on top already keeps its state.
    public Task OpenOnRootAsync(string route)
    {
        var page = FindPage(route) ?? throw NoPage(route);
        return ChangeAsync(() =>
        {
            if (IsSamePage(_entries[^1], page))
            {
                return;
            }

            GoBackTo(1);
            if (!IsSamePage(_entries[0], page))
            {
                _entries.Add(page);
            }
        });
    }

    public Task GoBackAsync()
    {
        return ChangeAsync(() => GoBackTo(_entries.Count - 1));
    }

    public Task GoBackToRootAsync()
    {
        return ChangeAsync(() => GoBackTo(1));
    }

    // The user went back natively (back button, swipe) and the host reports how many pages are left.
    public void OnNativeBack(int remainingPageCount)
    {
        GoBackTo(remainingPageCount);
        Changed?.Invoke();
    }

    private NavigationEntry? FindPage(string route)
    {
        foreach (var pageRoute in _routes)
        {
            if (pageRoute.Template.TryMatch(route, out var parameters))
            {
                return new NavigationEntry(++_lastEntryId, route, pageRoute.PageType, parameters);
            }
        }

        return null;
    }

    private static ArgumentException NoPage(string route)
    {
        return new ArgumentException($"No page has the route \"{route}\".", nameof(route));
    }

    private static bool IsSamePage(NavigationEntry entry, NavigationEntry other)
    {
        return entry.PageType == other.PageType
            && entry.Parameters.Count == other.Parameters.Count
            && entry.Parameters.All(parameter => other.Parameters.TryGetValue(parameter.Key, out var value) && Equals(value, parameter.Value));
    }

    private void GoBackTo(int pageCount)
    {
        if (pageCount >= 1 && pageCount < _entries.Count)
        {
            _entries.RemoveRange(pageCount, _entries.Count - pageCount);
        }
    }

    private Task ChangeAsync(Action change)
    {
        return _dispatcher.InvokeAsync(() =>
        {
            change();
            Changed?.Invoke();
        });
    }
}
