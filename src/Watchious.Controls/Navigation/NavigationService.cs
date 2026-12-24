using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Watchious.Essentials;

namespace Watchious.Navigation;

internal sealed class NavigationEntry(
    long id,
    string route,
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type pageType,
    IReadOnlyDictionary<string, object?> parameters,
    StoredPageState? state = null)
{
    public long Id { get; } = id;

    public string Route { get; } = route;

    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
    public Type PageType { get; } = pageType;

    public IReadOnlyDictionary<string, object?> Parameters { get; } = parameters;

    public StoredPageState State { get; } = state ?? new StoredPageState();
}

internal sealed class NavigationService : INavigation
{
    private static readonly Dictionary<string, object?> NoParameters = [];

    private readonly List<PageRoute> _routes;
    private readonly WatchEvents _events;
    // Replaced, never changed: Save reads it on another thread.
    private volatile IReadOnlyList<NavigationEntry> _entries;
    private long _lastEntryId;
    private bool _isShown;
    // The renderer's once the app is on a host. Without one, the stack changes all the same, and the next host shows it.
    private Dispatcher _dispatcher = Dispatcher.CreateDefault();

    public NavigationService(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type rootPageType,
        IEnumerable<PageRoute> routes,
        WatchEvents events)
    {
        _events = events;
        // More specific routes first: literal segments before parameters, constrained parameters before
        // unconstrained ones, a route without an optional parameter before one with it.
        _routes = [.. routes.OrderByDescending(route => route.Template.Precedence)];
        var rootRoute = _routes.FirstOrDefault(route => route.PageType == rootPageType && !route.Template.HasParameters);
        _entries = [new NavigationEntry(++_lastEntryId, rootRoute?.Template.Template ?? "/", rootPageType, NoParameters)];
    }

    public event EventHandler<NavigatedEventArgs>? Navigated;

    // For the root component, on the renderer's dispatcher: the stack changed, and Navigated was raised.
    public event Action? Changed;

    // Lets a test check that every subscriber unsubscribed when it was disposed.
    public bool HasChangedSubscribers => Changed is not null;

    public IReadOnlyList<NavigationEntry> Entries => _entries;

    public IReadOnlyList<string> Stack => [.. _entries.Select(entry => entry.Route)];

    public bool CanGoBack => _entries.Count > 1;

    public void Start(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _isShown = true;
    }

    // The stack and the state of its pages, from any thread. Null when they are as in an app that was just started.
    public string? Save()
    {
        var pages = _entries.Select(entry => new SavedPage(entry.Route, entry.State.Values)).ToList();
        return pages.Count == 1 && pages[0].State is null
            ? null
            : JsonSerializer.Serialize(new SavedStack(pages), SavedStackJsonContext.Default.SavedStack);
    }

    // Before the first page is rendered. Afterwards, or once the app has opened a page itself, the stack stays as it is. Leaves
    // out what is no page any more: another version of the app may have saved it.
    public void Restore(string saved)
    {
        if (_isShown || _entries.Count > 1)
        {
            return;
        }

        var root = _entries[0];
        var entries = new List<NavigationEntry> { root };
        foreach (var page in ReadPages(saved))
        {
            var state = new StoredPageState(page.State);
            if (page.Route == root.Route && entries.Count == 1)
            {
                entries[0] = new NavigationEntry(root.Id, root.Route, root.PageType, root.Parameters, state);
                continue;
            }

            var entry = FindPage(page.Route, state);
            if (entry is not null)
            {
                entries.Add(entry);
            }
        }

        _entries = entries;
    }

    public bool HasPage(string route)
    {
        return _routes.Any(pageRoute => pageRoute.Template.TryMatch(route, out _));
    }

    public Task GoToAsync(string route)
    {
        var page = FindPage(route) ?? throw NoPage(route);
        return ChangeAsync(() => _entries = [.. _entries, page]);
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
                _entries = [.. _entries, page];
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
        Change(() => GoBackTo(remainingPageCount));
    }

    private static IReadOnlyList<SavedPage> ReadPages(string saved)
    {
        try
        {
            return JsonSerializer.Deserialize(saved, SavedStackJsonContext.Default.SavedStack)?.Pages ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private NavigationEntry? FindPage(string route, StoredPageState? state = null)
    {
        foreach (var pageRoute in _routes)
        {
            if (pageRoute.Template.TryMatch(route, out var parameters))
            {
                return new NavigationEntry(++_lastEntryId, route, pageRoute.PageType, parameters, state);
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
            _entries = [.. _entries.Take(pageCount)];
        }
    }

    private Task ChangeAsync(Action change)
    {
        return _dispatcher.InvokeAsync(() => Change(change));
    }

    private void Change(Action change)
    {
        var previous = _entries[^1];
        change();
        var current = _entries[^1];
        if (current == previous)
        {
            return;
        }

        // First, as a page may open another one in its OnAppearing, which Changed calls.
        _events.Raise(Navigated, this, new NavigatedEventArgs(previous.Route, current.Route));
        Changed?.Invoke();
    }
}
