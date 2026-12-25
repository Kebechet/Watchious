using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Navigation;

internal sealed partial class NavigationService : INavigation
{
    private static readonly Dictionary<string, object?> NoParameters = [];

    private readonly List<PageRoute> _routes;
    private readonly WatchEvents _events;
    private readonly ILogger _logger;
    private readonly NavigationEntry _appRoot;
    private readonly AsyncLocal<EventHandlerRun?> _currentHandler = new();
    // Replaced, never changed: Save reads it on another thread.
    private volatile IReadOnlyList<NavigationEntry> _entries;
    private long _lastEntryId;
    private bool _isShown;
    // The renderer's once the app is on a host. Without one, the stack changes all the same, and the next host shows it.
    private Dispatcher _dispatcher = Dispatcher.CreateDefault();

    public NavigationService(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type rootPageType,
        IEnumerable<PageRoute> routes,
        WatchEvents events,
        ILogger<NavigationService> logger)
    {
        _events = events;
        _logger = logger;
        // More specific routes first: literal segments before parameters, constrained parameters before
        // unconstrained ones, a route without an optional parameter before one with it.
        _routes = [.. routes.OrderByDescending(route => route.Template.Precedence)];
        var rootRoute = _routes.FirstOrDefault(route => route.PageType == rootPageType && !route.Template.HasParameters);
        _appRoot = new NavigationEntry(++_lastEntryId, rootRoute?.Template.Template ?? "/", rootPageType, NoParameters);
        _entries = [_appRoot];
    }

    public event EventHandler<NavigatingEventArgs>? Navigating;

    public event EventHandler<NavigatedEventArgs>? Navigated;

    // For the root component, on the renderer's dispatcher: the stack changed, and Navigated was raised.
    public event Action? Changed;

    // Lets a test check that every subscriber unsubscribed when it was disposed.
    public bool HasChangedSubscribers => Changed is not null;

    public IReadOnlyList<NavigationEntry> Entries => _entries;

    public IReadOnlyList<string> Stack => [.. _entries.Select(entry => entry.Route)];

    public IReadOnlyList<string> ModalStack => [.. _entries.Where(entry => entry.IsModal).Select(entry => entry.Route)];

    public bool CanGoBack => _entries.Count > 1;

    public void Start(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _isShown = true;
    }

    // The stack and the state of its pages, from any thread, up to the first page that another process couldn't show. Null when they
    // are as in an app that was just started.
    public string? Save()
    {
        var pages = _entries.TakeWhile(entry => entry.CanBeSaved).Select(entry => new SavedPage(entry.Route, entry.State.Values, entry.IsModal)).ToList();
        return pages.Count == 0 || (pages.Count == 1 && pages[0].State is null && pages[0].Route == _appRoot.Route)
            ? null
            : JsonSerializer.Serialize(new SavedStack(pages), SavedStackJsonContext.Default.SavedStack);
    }

    // Before the first page is rendered. Afterwards, or once the app has opened a page itself, the stack stays as it is. Leaves
    // out what is no page any more: another version of the app may have saved it.
    public void Restore(string saved)
    {
        if (_isShown || _entries.Count > 1 || _entries[0] != _appRoot)
        {
            return;
        }

        var entries = new List<NavigationEntry> { _appRoot };
        var pages = ReadPages(saved);
        for (var index = 0; index < pages.Count; index++)
        {
            var route = pages[index].Route;
            var state = new StoredPageState(pages[index].State);
            var entry = index == 0 && route == _appRoot.Route
                ? new NavigationEntry(_appRoot.Id, route, _appRoot.PageType, _appRoot.Parameters, state)
                : FindPage(route, state: state);
            if (entry is null)
            {
                continue;
            }

            // An app may have made another page its root ("//home").
            if (index == 0)
            {
                entries[0] = entry;
            }
            else
            {
                entry.IsModal = pages[index].IsModal;
                entries.Add(entry);
            }
        }

        _entries = entries;
    }

    public bool HasPage(string route)
    {
        return TryFindPage(route, out _, out _, out _);
    }

    public Task GoToAsync(string route)
    {
        return OpenAsync(route, null, null, false);
    }

    public Task GoToAsync(string route, IDictionary<string, object?> parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return OpenAsync(route, parameters, null, false);
    }

    public Task<TResult?> GoToForResultAsync<TResult>(string route, IDictionary<string, object?>? parameters = null)
    {
        return OpenForResultAsync<TResult>(route, parameters, false);
    }

    public Task PushModalAsync(string route)
    {
        return OpenAsync(route, null, null, true);
    }

    public Task PushModalAsync(string route, IDictionary<string, object?> parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return OpenAsync(route, parameters, null, true);
    }

    public Task<TResult?> PushModalForResultAsync<TResult>(string route, IDictionary<string, object?>? parameters = null)
    {
        return OpenForResultAsync<TResult>(route, parameters, true);
    }

    public Task PopModalAsync()
    {
        return ChangeAsync(entries =>
        {
            var modal = entries.LastOrDefault(entry => entry.IsModal);
            return modal is null ? entries : [.. entries.TakeWhile(entry => entry != modal)];
        });
    }

    // The page on top of the root page, in one change. A page that is on top already keeps its state.
    public Task OpenOnRootAsync(string route)
    {
        var page = FindPage(route) ?? throw NoPage(route);
        return ChangeAsync(entries => entries[^1].IsSamePage(page) ? entries : GoToRootPage(entries, page) ?? [entries[0], page]);
    }

    public Task GoBackAsync()
    {
        return GoBackWithResultAsync(null);
    }

    public Task GoBackWithResultAsync(object? result)
    {
        return ChangeAsync(entries => GoBack(entries, entries.Count - 1), result);
    }

    public Task GoBackToRootAsync()
    {
        return ChangeAsync(entries => GoBack(entries, 1));
    }

    // The user went back natively (back button, swipe) and the host reports how many pages are left. False when the pages stay, which the
    // host has to show again.
    public bool OnNativeBack(int remainingPageCount)
    {
        var entries = _entries;
        var remaining = GoBack(entries, remainingPageCount);
        if (remaining == entries)
        {
            return true;
        }

        if (IsCancelled(entries, remaining))
        {
            return false;
        }

        Show(remaining, _currentHandler.Value, null);
        return true;
    }

    // For the renderer, on its dispatcher: an event handler of the page on top, whose navigation is dropped once another page is
    // there (TryChange).
    public async Task RunEventHandlerAsync(Func<Task> handler)
    {
        var run = new EventHandlerRun(_entries[^1]);
        _currentHandler.Value = run;
        try
        {
            await handler();
        }
        finally
        {
            // What the handler started and didn't wait for, such as a timer, goes on in the same context, and may navigate whenever.
            run.HasEnded = true;
        }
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

    private async Task<TResult?> OpenForResultAsync<TResult>(string route, IDictionary<string, object?>? parameters, bool isModal)
    {
        // Asynchronously, so that the page that waits goes on once this change of the stack is done.
        var result = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var isOpened = await OpenAsync(route, parameters, result, isModal);
        if (!isOpened)
        {
            return default;
        }

        var value = await result.Task;
        if (value is null)
        {
            return default;
        }

        if (value is not TResult)
        {
            throw new InvalidCastException($"The page \"{route}\" returned a {value.GetType()} instead of a {typeof(TResult)}.");
        }

        return (TResult)value;
    }

    private Task<bool> OpenAsync(string route, IDictionary<string, object?>? parameters, TaskCompletionSource<object?>? result, bool isModal)
    {
        ArgumentNullException.ThrowIfNull(route);
        var change = RouteChange.Parse(route);
        if (result is not null && (change.ReplacesStack || change.PagesToClose > 0))
        {
            throw new ArgumentException($"\"{route}\" closes the page that waits for the result.", nameof(route));
        }

        if (isModal && (change.ReplacesStack || change.Route is null))
        {
            throw new ArgumentException($"\"{route}\" opens no page over the others, as a modal page is.", nameof(route));
        }

        if (change.Route is null)
        {
            return parameters is null
                ? ChangeAsync(entries => GoBack(entries, Math.Max(1, entries.Count - change.PagesToClose)))
                : throw new ArgumentException($"\"{route}\" opens no page that could get the parameters.", nameof(parameters));
        }

        var page = FindPage(change.Route, parameters, result) ?? throw NoPage(route);
        if (change.ReplacesStack)
        {
            return ChangeAsync(entries => GoToRootPage(entries, page) ?? [page]);
        }

        return ChangeAsync(entries =>
        {
            var kept = entries.Take(entries.Count - change.PagesToClose).ToList();
            // A page in place of a modal one stays in its sheet.
            page.IsModal = kept.Count > 0 && (isModal || (kept.Count < entries.Count && entries[kept.Count].IsModal));
            return [.. kept, page];
        });
    }

    private NavigationEntry? FindPage(
        string route,
        IDictionary<string, object?>? parameters = null,
        TaskCompletionSource<object?>? result = null,
        StoredPageState? state = null)
    {
        if (!TryFindPage(route, out var pageRoute, out var values, out _))
        {
            return null;
        }

        foreach (var (name, value) in parameters ?? NoParameters)
        {
            values[name] = value;
        }

        return new NavigationEntry(Interlocked.Increment(ref _lastEntryId), route, pageRoute.PageType, values, state)
        {
            Result = result,
            CanBeSaved = result is null && (parameters is null || parameters.Count == 0),
        };
    }

    // The page of a route with the values in it. The problem says why there is none.
    private bool TryFindPage(
        string route,
        [NotNullWhen(true)] out PageRoute? pageRoute,
        [NotNullWhen(true)] out Dictionary<string, object?>? parameters,
        [NotNullWhen(false)] out string? problem)
    {
        foreach (var candidate in _routes)
        {
            if (candidate.Template.TryMatch(route, out parameters))
            {
                pageRoute = candidate;
                return QueryString.TryRead(route, candidate.PageType, parameters, out problem);
            }
        }

        pageRoute = null;
        parameters = null;
        problem = $"No page has the route \"{route}\".";
        return false;
    }

    private ArgumentException NoPage(string route)
    {
        TryFindPage(RouteChange.Parse(route).Route ?? route, out _, out _, out var problem);
        return new ArgumentException(problem, nameof(route));
    }

    // Back to the root page when it is the one to show, which keeps its state. Null when it is another.
    private static IReadOnlyList<NavigationEntry>? GoToRootPage(IReadOnlyList<NavigationEntry> entries, NavigationEntry page)
    {
        return entries[0].IsSamePage(page) ? GoBack(entries, 1) : null;
    }

    private static IReadOnlyList<NavigationEntry> GoBack(IReadOnlyList<NavigationEntry> entries, int pageCount)
    {
        return pageCount >= 1 && pageCount < entries.Count ? [.. entries.Take(pageCount)] : entries;
    }

    private Task<bool> ChangeAsync(Func<IReadOnlyList<NavigationEntry>, IReadOnlyList<NavigationEntry>> change, object? result = null)
    {
        var handler = _currentHandler.Value;
        return _dispatcher.InvokeAsync(() => TryChange(change, handler, result));
    }

    // False when the stack stays as it is.
    private bool TryChange(Func<IReadOnlyList<NavigationEntry>, IReadOnlyList<NavigationEntry>> change, EventHandlerRun? handler, object? result)
    {
        var entries = _entries;
        var changed = change(entries);
        if (changed == entries)
        {
            return false;
        }

        if (handler is not null && !handler.MayNavigateFrom(entries[^1]))
        {
            LogDroppedNavigation(changed[^1].Route, entries[^1].Route);
            return false;
        }

        if (IsCancelled(entries, changed))
        {
            return false;
        }

        Show(changed, handler, result);
        return true;
    }

    private bool IsCancelled(IReadOnlyList<NavigationEntry> entries, IReadOnlyList<NavigationEntry> changed)
    {
        var args = new NavigatingEventArgs(entries[^1].Route, changed[^1].Route);
        _events.Raise(Navigating, this, args);
        return args.IsCancelled;
    }

    private void Show(IReadOnlyList<NavigationEntry> entries, EventHandlerRun? handler, object? result)
    {
        var previousEntries = _entries;
        if (entries == previousEntries)
        {
            return;
        }

        _entries = entries;
        handler?.PagesOnTop.Add(entries[^1]);
        // First, as a page may open another one in its OnAppearing, which Changed calls.
        _events.Raise(Navigated, this, new NavigatedEventArgs(previousEntries[^1].Route, entries[^1].Route));
        Changed?.Invoke();
        foreach (var closed in previousEntries.Except(entries))
        {
            closed.Result?.TrySetResult(closed == previousEntries[^1] ? result : null);
        }
    }

    [LoggerMessage(LogLevel.Information, "Didn't navigate to {Route}: the page whose event handler asked for it is no longer on top, {TopRoute} is.")]
    private partial void LogDroppedNavigation(string route, string topRoute);

    private sealed class EventHandlerRun(NavigationEntry page)
    {
        // The page of the event, and the ones that this handler put on top itself.
        public HashSet<NavigationEntry> PagesOnTop { get; } = [page];

        public bool HasEnded { get; set; }

        public bool MayNavigateFrom(NavigationEntry top)
        {
            return HasEnded || PagesOnTop.Contains(top);
        }
    }
}
