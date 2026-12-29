using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Components;

namespace Watchious.Testing;

/// <summary>How a test starts an app and looks at it.</summary>
public abstract class WatchScreenOptions
{
    /// <summary>How long the methods that wait for something do so at most.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>The page to open on top of the app's first one, as a tapped notification does: "/session/calm/3".</summary>
    public string? Route { get; set; }

    /// <summary>
    /// Whether an exception that the app didn't catch fails the test: the next call of WatchScreen or TestControl throws an
    /// AppErrorException with it.
    /// </summary>
    /// <remarks>
    /// False for a test about just that, which reads WatchScreen.Errors.
    /// </remarks>
    public bool ThrowsAppErrors { get; set; } = true;
}

/// <summary>What an app shows, for a test to look at and to use.</summary>
/// <remarks>
/// Only the page on top is there, or the dialog over it, as for a user; what a page has to be scrolled to counts as shown, as
/// do the shown tab of a TabView and the first child of a ViewThatFits. A Virtualize has its first rows, and the others after
/// ScrollToAsync.
/// </remarks>
public abstract class WatchScreen : IAsyncDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);
    private static readonly string[] DescribedAttributes = ["Subtitle", "Value", "IsOn", "IsChecked", "SelectedIndex", "Description", "AutomationId"];

    private readonly WatchScreenOptions _options;
    private HostTree _tree = new();
    private readonly List<Exception> _errors = [];
    private HashSet<(UiNode Node, string EventName, string Id)> _scrollRequests = [];
    private TaskCompletionSource _changed = NewSignal();

    private protected WatchScreen(WatchScreenOptions options)
    {
        _options = options;
    }

    /// <summary>The route of the page on top: "/session/calm/3".</summary>
    public string Route => Read(() => TopPage()?.Attributes.GetValueOrDefault("Route") ?? "");

    /// <summary>The Title of the page on top. Empty without one.</summary>
    public string Title => Read(() => TopPage()?.Attributes.GetValueOrDefault("Title") ?? "");

    /// <summary>The exceptions that the app didn't catch, the oldest first.</summary>
    public IReadOnlyList<Exception> Errors => Read<IReadOnlyList<Exception>>(() => [.. _errors]);

    // Of the tree, which changes on the app's threads.
    internal Lock Lock { get; } = new();

    internal bool HasPage => Read(() => TopPage() is not null);

    /// <summary>
    /// Finds the only control of a kind that shows a text, such as Find&lt;Button&gt;("+1") and Find&lt;Label&gt;("Count: 1"),
    /// or that has an AutomationId.
    /// </summary>
    /// <remarks>
    /// The text is what the user sees of the control (its Text, Title, Header, Footer, Message or Placeholder) or its
    /// Description.
    /// </remarks>
    /// <typeparam name="TControl">The kind of control.</typeparam>
    /// <param name="text">The text that it shows.</param>
    /// <param name="automationId">Its AutomationId.</param>
    /// <returns>The control.</returns>
    /// <exception cref="ControlNotFoundException">There is none, or more than one.</exception>
    public TestControl Find<TControl>(string? text = null, string? automationId = null)
        where TControl : IComponent
    {
        return FindOne(new ControlQuery(typeof(TControl), text, automationId), null);
    }

    /// <summary>Finds the only control of any kind, a dialog too, whose text is its title or its message.</summary>
    /// <param name="text">The text that it shows.</param>
    /// <param name="automationId">Its AutomationId.</param>
    /// <returns>The control.</returns>
    /// <exception cref="ControlNotFoundException">There is none, or more than one.</exception>
    public TestControl Find(string? text = null, string? automationId = null)
    {
        return FindOne(new ControlQuery(null, text, automationId), null);
    }

    /// <summary>Finds the controls of a kind.</summary>
    /// <typeparam name="TControl">The kind of control.</typeparam>
    /// <param name="text">The text that they show.</param>
    /// <param name="automationId">Their AutomationId.</param>
    /// <returns>The controls, from top to bottom. Empty when there is none.</returns>
    public IReadOnlyList<TestControl> FindAll<TControl>(string? text = null, string? automationId = null)
        where TControl : IComponent
    {
        return FindAll(new ControlQuery(typeof(TControl), text, automationId), null);
    }

    /// <summary>Finds controls of any kind.</summary>
    /// <param name="text">The text that they show.</param>
    /// <param name="automationId">Their AutomationId.</param>
    /// <returns>The controls, from top to bottom. Empty when there is none.</returns>
    public IReadOnlyList<TestControl> FindAll(string? text = null, string? automationId = null)
    {
        return FindAll(new ControlQuery(null, text, automationId), null);
    }

    /// <summary>Waits for a control that shows up later, such as once a request has been answered.</summary>
    /// <typeparam name="TControl">The kind of control.</typeparam>
    /// <param name="text">The text that it shows.</param>
    /// <param name="automationId">Its AutomationId.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>The control.</returns>
    /// <exception cref="TimeoutException">It didn't show up in the options' Timeout.</exception>
    public Task<TestControl> WaitForAsync<TControl>(string? text = null, string? automationId = null, CancellationToken cancellationToken = default)
        where TControl : IComponent
    {
        return WaitForAsync(new ControlQuery(typeof(TControl), text, automationId), cancellationToken);
    }

    /// <summary>Waits for a control of any kind that shows up later.</summary>
    /// <param name="text">The text that it shows.</param>
    /// <param name="automationId">Its AutomationId.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <returns>The control.</returns>
    /// <exception cref="TimeoutException">It didn't show up in the options' Timeout.</exception>
    public Task<TestControl> WaitForAsync(string? text = null, string? automationId = null, CancellationToken cancellationToken = default)
    {
        return WaitForAsync(new ControlQuery(null, text, automationId), cancellationToken);
    }

    /// <summary>Scrolls to a row of a Virtualize, of which only those near the screen are there.</summary>
    /// <remarks>Looks for it from the first row down, as a user does, and more items load on the way.</remarks>
    /// <typeparam name="TControl">The kind of control.</typeparam>
    /// <param name="text">The text that it shows.</param>
    /// <param name="automationId">Its AutomationId.</param>
    /// <param name="cancellationToken">Stops the search.</param>
    /// <returns>The control.</returns>
    /// <exception cref="ControlNotFoundException">It isn't there at the end.</exception>
    public Task<TestControl> ScrollToAsync<TControl>(string? text = null, string? automationId = null, CancellationToken cancellationToken = default)
        where TControl : IComponent
    {
        return ScrollToAsync(new ControlQuery(typeof(TControl), text, automationId), cancellationToken);
    }

    /// <summary>Scrolls to a row of a Virtualize that has a control of any kind.</summary>
    /// <param name="text">The text that it shows.</param>
    /// <param name="automationId">Its AutomationId.</param>
    /// <param name="cancellationToken">Stops the search.</param>
    /// <returns>The control.</returns>
    /// <exception cref="ControlNotFoundException">It isn't there at the end.</exception>
    public Task<TestControl> ScrollToAsync(string? text = null, string? automationId = null, CancellationToken cancellationToken = default)
    {
        return ScrollToAsync(new ControlQuery(null, text, automationId), cancellationToken);
    }

    /// <summary>Waits until something is so.</summary>
    /// <remarks>
    /// <code>
    /// await watch.WaitUntilAsync(() =&gt; watch.FindAll&lt;Label&gt;("Loading").Count == 0);
    /// </code>
    /// A control that the condition doesn't find counts as false.
    /// </remarks>
    /// <param name="condition">What to wait for.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    /// <param name="description">The condition's own code, for the error message.</param>
    /// <returns>A task that ends once it is so.</returns>
    /// <exception cref="TimeoutException">It wasn't so in the options' Timeout.</exception>
    public Task WaitUntilAsync(
        Func<bool> condition,
        CancellationToken cancellationToken = default,
        [CallerArgumentExpression(nameof(condition))] string description = "")
    {
        return WaitUntilAsync(condition, _options.Timeout, description, cancellationToken);
    }

    private async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout, string description, CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        while (true)
        {
            // Before the look at the screen, so that no change in between is missed.
            var changed = Read(() => _changed.Task);
            ControlNotFoundException? missing = null;
            try
            {
                if (condition())
                {
                    return;
                }
            }
            catch (ControlNotFoundException exception)
            {
                missing = exception;
            }

            var left = timeout - watch.Elapsed;
            if (left <= TimeSpan.Zero)
            {
                throw new TimeoutException(
                    missing?.Message ?? string.Create(CultureInfo.InvariantCulture, $"Waited {timeout.TotalSeconds:0.#} s in vain for {description}. {DescribeShown()}"),
                    missing);
            }

            // The condition may be about something else than the screen, which signals nothing.
            await Task.WhenAny(changed, Task.Delay(left < PollInterval ? left : PollInterval, cancellationToken));
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    /// <summary>
    /// Goes back as the user does: the swipe or the back button, which the page may refuse (IPage.IsBackEnabled) or decide
    /// itself about (OnBackButtonPressedAsync).
    /// </summary>
    /// <remarks>It closes a dialog without an answer, a confirmation before its time is up, and a modal page.</remarks>
    /// <returns>Completes once the app has handled it.</returns>
    public Task GoBackAsync()
    {
        var (node, name, value) = Read<(UiNode, string, string?)>(() =>
        {
            ThrowIfFailed();
            var top = FindTop();
            if (top?.Type == "Dialog")
            {
                return (top, "dismissed", null);
            }

            var pageCount = Stack()!.Children.Count(child => child.Type == "Page");
            if (top is null || pageCount < 2)
            {
                throw new InvalidOperationException("This is the app's first page: going back leaves the app.");
            }

            if (top.Attributes.GetValueOrDefault("IsBackEnabled") == "false")
            {
                throw new InvalidOperationException($"The page {Route} doesn't let the user go back (IPage.IsBackEnabled).");
            }

            return top.Events.ContainsKey("backpressed") ? (top, "backpressed", null) : (Stack()!, "back", $"{pageCount - 1}");
        });
        return UseAsync(node, name, value);
    }

    /// <summary>
    /// Opens a page as a tapped notification does: on the app's first one. The app's ILaunchRouteHandler decides.
    /// </summary>
    /// <param name="route">The page's route.</param>
    /// <returns>Completes once the app has handled it.</returns>
    public async Task OpenRouteAsync(string route)
    {
        ArgumentNullException.ThrowIfNull(route);
        var hasPage = await TryOpenRouteAsync(route);
        if (!hasPage)
        {
            throw new ArgumentException($"The app has no page for {route}.", nameof(route));
        }

        Read(ThrowIfFailed);
    }

    /// <summary>What is on the screen. The exceptions of this class have it too.</summary>
    /// <returns>A control a line.</returns>
    public string Describe()
    {
        return Read(() =>
        {
            var top = FindTop();
            return top is null ? "" : DescribeChildren(top);
        });
    }

    /// <summary>Ends the test's use of the watch.</summary>
    /// <returns>A task that ends once it has.</returns>
    public abstract ValueTask DisposeAsync();

    internal TestControl FindOne(ControlQuery query, UiNode? within)
    {
        var found = FindAll(query, within);
        return found.Count == 1
            ? found[0]
            : throw new ControlNotFoundException($"{(found.Count == 0 ? $"The screen has no {query}." : $"The screen has {found.Count} of these: {query}. FindAll finds them all.")} {DescribeShown()}");
    }

    internal IReadOnlyList<TestControl> FindAll(ControlQuery query, UiNode? within)
    {
        return Read<IReadOnlyList<TestControl>>(() =>
        {
            ThrowIfFailed();
            var top = FindTop();
            if (top is null || (within is not null && !IsShown(within)))
            {
                return [];
            }

            IEnumerable<UiNode> candidates = within is null ? [top, .. Shown(top)] : Shown(within);
            return [.. candidates.Where(query.Matches).Select(node => new TestControl(this, node))];
        });
    }

    // One that the app draws itself, by the Id of its element.
    internal UiNode? FindNotification(string id)
    {
        return Read(() => Notifications().FirstOrDefault(node => node.Attributes.GetValueOrDefault("Id") == id));
    }

    internal string Describe(UiNode node)
    {
        return Read(() => DescribeChildren(node));
    }

    // Sends an event as the watch does, and completes once the app has handled it, or waits for something itself. The result ends with
    // the rest of the app's work.
    internal async Task<Task> UseAsync(UiNode node, string eventName, string? value)
    {
        while (true)
        {
            var handlerId = Read(() => node.Events[eventName]);
            var answer = await DispatchAsync(handlerId, eventName, value);
            Read(ThrowIfFailed);
            if (answer.Problem is null)
            {
                return answer.Rest;
            }

            // The page has drawn the control anew since it was read, such as one with a timer. Its handler is another one now.
            var isOutdated = Read(() => IsShown(node) && node.Events.TryGetValue(eventName, out var newId) && newId != handlerId);
            if (!isOutdated)
            {
                throw new InvalidOperationException($"The app couldn't take the {eventName} event: {answer.Problem}");
            }
        }
    }

    internal void Read(Action read)
    {
        lock (Lock)
        {
            read();
        }
    }

    internal T Read<T>(Func<T> read)
    {
        lock (Lock)
        {
            return read();
        }
    }

    // Under the lock, as all that follows. Whether the user could see it, if need be after scrolling.
    internal bool IsShown(UiNode node)
    {
        var top = FindTop();
        IEnumerable<UiNode> shown = top is null ? Notifications() : [top, .. Notifications()];
        return shown.Any(root => node == root || Shown(root).Contains(node));
    }

    internal void ThrowIfFailed()
    {
        if (_options.ThrowsAppErrors && _errors.Count > 0)
        {
            throw new AppErrorException(_errors[0]);
        }
    }

    private protected abstract Task<EventAnswer> DispatchAsync(ulong eventHandlerId, string eventName, string? value);

    // False when the app has no such page.
    private protected abstract Task<bool> TryOpenRouteAsync(string route);

    private protected async Task ShowFirstPageAsync(TimeSpan timeout)
    {
        await WaitUntilAsync(() => HasPage, timeout, "the app's first page", CancellationToken.None);
        if (_options.Route is not null)
        {
            await OpenRouteAsync(_options.Route);
        }
    }

    // For an app that starts again.
    private protected void Clear()
    {
        lock (Lock)
        {
            _tree = new HostTree();
        }

        SignalChange();
    }

    private protected void ApplyPatches(ReadOnlySpan<byte> patches)
    {
        lock (Lock)
        {
            _tree.ApplyBuffer(patches);
        }

        SignalChange();
    }

    // Under the lock. The ones that are new since the last call.
    private protected IReadOnlyList<ScrollRequest> TakeScrollRequests()
    {
        var requests = ScrollRequest.FindAll(_tree.Root);
        var added = requests.Where(request => !_scrollRequests.Contains((request.Node, request.EventName, request.Id))).ToList();
        _scrollRequests = [.. requests.Select(request => (request.Node, request.EventName, request.Id))];
        return added;
    }

    private protected void AddError(Exception exception)
    {
        lock (Lock)
        {
            if (!_errors.Contains(exception))
            {
                _errors.Add(exception);
            }
        }

        SignalChange();
    }

    private static TaskCompletionSource NewSignal()
    {
        return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    // Without invisible controls, the tabs next to the shown one, and what a ViewThatFits has for smaller screens.
    private static IEnumerable<UiNode> ShownChildren(UiNode node)
    {
        // A Section's header and footer, an item of a Virtualize and the sides of a SwipeView are no controls, but can have some.
        var children = node.Children
            .SelectMany(child => child.Type is "SectionHeader" or "SectionFooter" or "VirtualizeItem" or "LeftItems" or "RightItems" ? child.Children : [child])
            .Where(child => child.Type != UiNode.TextType && child.Attributes.GetValueOrDefault("IsVisible") != "false");
        return node.Type switch
        {
            "TabView" => ShownTab(children.Where(child => child.Type == "Tab").ToList(), node),
            "ViewThatFits" => children.Take(1),
            _ => children,
        };
    }

    // The last one when the page has taken away the tabs behind it.
    private static IEnumerable<UiNode> ShownTab(List<UiNode> tabs, UiNode tabView)
    {
        var index = int.Parse(tabView.Attributes["SelectedIndex"]!, CultureInfo.InvariantCulture);
        return tabs.Skip(Math.Clamp(index, 0, Math.Max(tabs.Count - 1, 0))).Take(1);
    }

    private static IEnumerable<UiNode> Shown(UiNode node)
    {
        return ShownChildren(node).SelectMany(child => Shown(child).Prepend(child));
    }

    private static string DescribeChildren(UiNode node)
    {
        return string.Concat(ShownChildren(node).Select(child => Describe(child, "")));
    }

    private static string Describe(UiNode node, string indent)
    {
        var text = ControlQuery.TextOf(node);
        var footer = node.Type == "Section" ? ControlQuery.FooterOf(node) : "";
        return $"{indent}{node.Type}"
            + (text.Length == 0 ? "" : $" \"{text}\"")
            + (footer.Length == 0 ? "" : $" Footer=\"{footer}\"")
            + string.Concat(DescribedAttributes.Where(node.Attributes.ContainsKey).Select(name => $" {name}=\"{node.Attributes[name]}\""))
            + (node.Attributes.GetValueOrDefault("IsEnabled") == "false" ? " (disabled)" : "")
            + (node.Attributes.GetValueOrDefault("IsPlaceholder") == "true" ? " (placeholder)" : "")
            + (node.Type == "Virtualize" ? $" ({new VirtualRows(node)})" : "")
            + "\n"
            + string.Concat(ShownChildren(node).Select(child => Describe(child, indent + "  ")));
    }

    private async Task<TestControl> WaitForAsync(ControlQuery query, CancellationToken cancellationToken)
    {
        TestControl? found = null;
        await WaitUntilAsync(
            () =>
            {
                found = FindOne(query, null);
                return true;
            },
            cancellationToken);
        return found!;
    }

    private async Task<TestControl> ScrollToAsync(ControlQuery query, CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        for (var index = 0; FindAll(query, null).Count == 0; index++)
        {
            var list = Read(() => FindVirtualize(index));
            if (list is null)
            {
                break;
            }

            await ScrollDownAsync(list, query, watch, cancellationToken);
        }

        return FindOne(query, null);
    }

    private UiNode? FindVirtualize(int index)
    {
        var top = FindTop();
        return top is null ? null : Shown(top).Where(node => node.Type == "Virtualize").ElementAtOrDefault(index);
    }

    private async Task ScrollDownAsync(UiNode list, ControlQuery query, Stopwatch watch, CancellationToken cancellationToken)
    {
        // As many as a watch shows.
        const int ShownCount = 5;
        var last = ShownCount - 1;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = Read(() => new VirtualRows(list).Count);
            if (count == 0)
            {
                return;
            }

            last = Math.Min(last, count - 1);
            var loading = await UseAsync(list, "range", string.Create(CultureInfo.InvariantCulture, $"{Math.Max(last - ShownCount + 1, 0)} {last}"));
            // Before the look at the rows, which come before the loading ends.
            var isLoading = !loading.IsCompleted;
            var rows = Read(() => IsShown(list) ? new VirtualRows(list) : null);
            var isAtEnd = rows is null || last >= rows.Count - 1;
            if (rows is null || (isAtEnd && !isLoading) || FindAll(query, null).Count > 0)
            {
                return;
            }

            if (watch.Elapsed > _options.Timeout)
            {
                throw new TimeoutException(string.Create(
                    CultureInfo.InvariantCulture, $"Scrolled for {_options.Timeout.TotalSeconds:0.#} s in vain to {query}. {DescribeShown()}"));
            }

            if (isAtEnd)
            {
                await WaitForRowsAsync(list, rows.Count, loading, watch, cancellationToken);
            }

            last = Math.Max(rows.Last, last + 1);
        }
    }

    // Until the list has others, the app has none for it, or the time is up.
    private async Task WaitForRowsAsync(UiNode list, int count, Task loading, Stopwatch watch, CancellationToken cancellationToken)
    {
        while (!loading.IsCompleted && watch.Elapsed <= _options.Timeout)
        {
            var changed = Read(() => _changed.Task);
            if (Read(() => !IsShown(list) || new VirtualRows(list).Count != count))
            {
                return;
            }

            await Task.WhenAny(loading, changed, Task.Delay(PollInterval, cancellationToken));
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    private string DescribeShown()
    {
        var shown = Describe();
        return shown.Length == 0 ? "The screen is empty." : $"The page {Route} shows:\n{shown}";
    }

    private void SignalChange()
    {
        TaskCompletionSource changed;
        lock (Lock)
        {
            changed = _changed;
            _changed = NewSignal();
        }

        changed.TrySetResult();
    }

    private UiNode? Stack()
    {
        return _tree.Root.Children.FirstOrDefault();
    }

    private UiNode? TopPage()
    {
        return Stack()?.Children.LastOrDefault(child => child.Type == "Page");
    }

    // The dialog is after the pages.
    private UiNode? FindTop()
    {
        return Stack()?.Children.LastOrDefault(child => child.Type is "Page" or "Dialog");
    }

    // Those that the app draws itself. They aren't on the app's screen.
    private IEnumerable<UiNode> Notifications()
    {
        return Stack()?.Children.Where(child => child.Type == "Notification") ?? [];
    }
}
