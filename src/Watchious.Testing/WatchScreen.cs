using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Components;

namespace Watchious.Testing;

public abstract class WatchScreenOptions
{
    // How long the methods that wait for something do so at most.
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(10);

    // Whether an exception that the app didn't catch fails the test: the next call of WatchScreen or TestControl throws an
    // AppErrorException with it. False for a test about just that, which reads WatchScreen.Errors.
    public bool ThrowsAppErrors { get; set; } = true;
}

// What an app shows, for a test to look at and to use. Only the page on top is there, or the dialog over it, as for a user; what a
// page has to be scrolled to counts as shown, as do the shown tab of a TabView and the first child of a ViewThatFits.
public abstract class WatchScreen : IAsyncDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);
    private static readonly string[] DescribedAttributes = ["Subtitle", "Value", "IsOn", "SelectedIndex", "Description", "AutomationId"];

    private readonly WatchScreenOptions _options;
    private readonly HostTree _tree = new();
    private readonly List<Exception> _errors = [];
    private TaskCompletionSource _changed = NewSignal();

    private protected WatchScreen(WatchScreenOptions options)
    {
        _options = options;
    }

    // The route of the page on top: "/session/calm/3".
    public string Route => Read(() => TopPage()?.Attributes.GetValueOrDefault("Route") ?? "");

    // The Title of the page on top. Empty without one.
    public string Title => Read(() => TopPage()?.Attributes.GetValueOrDefault("Title") ?? "");

    // The exceptions that the app didn't catch, the oldest first.
    public IReadOnlyList<Exception> Errors => Read<IReadOnlyList<Exception>>(() => [.. _errors]);

    // Of the tree, which changes on the app's threads.
    internal Lock Lock { get; } = new();

    internal bool HasPage => Read(() => TopPage() is not null);

    // The only control of a kind that shows a text, such as Find<Button>("+1") and Find<Label>("Count: 1"), or that has an
    // AutomationId. The text is what the user sees of the control (its Text, Title, Header, Footer, Message or Placeholder) or its
    // Description. Throws a ControlNotFoundException when there is none, or more than one.
    public TestControl Find<TControl>(string? text = null, string? automationId = null)
        where TControl : IComponent
    {
        return FindOne(new ControlQuery(typeof(TControl), text, automationId), null);
    }

    // Of any kind, a dialog too, whose text is its title or its message.
    public TestControl Find(string? text = null, string? automationId = null)
    {
        return FindOne(new ControlQuery(null, text, automationId), null);
    }

    // From top to bottom. Empty when there is none.
    public IReadOnlyList<TestControl> FindAll<TControl>(string? text = null, string? automationId = null)
        where TControl : IComponent
    {
        return FindAll(new ControlQuery(typeof(TControl), text, automationId), null);
    }

    public IReadOnlyList<TestControl> FindAll(string? text = null, string? automationId = null)
    {
        return FindAll(new ControlQuery(null, text, automationId), null);
    }

    // For what shows up later, such as once a request has been answered. Throws a TimeoutException when it doesn't.
    public Task<TestControl> WaitForAsync<TControl>(string? text = null, string? automationId = null, CancellationToken cancellationToken = default)
        where TControl : IComponent
    {
        return WaitForAsync(new ControlQuery(typeof(TControl), text, automationId), cancellationToken);
    }

    public Task<TestControl> WaitForAsync(string? text = null, string? automationId = null, CancellationToken cancellationToken = default)
    {
        return WaitForAsync(new ControlQuery(null, text, automationId), cancellationToken);
    }

    // await watch.WaitUntilAsync(() => watch.FindAll<Label>("Loading").Count == 0);
    // A control that the condition doesn't find counts as false.
    public async Task WaitUntilAsync(
        Func<bool> condition,
        CancellationToken cancellationToken = default,
        [CallerArgumentExpression(nameof(condition))] string description = "")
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

            var left = _options.Timeout - watch.Elapsed;
            if (left <= TimeSpan.Zero)
            {
                throw new TimeoutException(
                    missing?.Message ?? string.Create(CultureInfo.InvariantCulture, $"Waited {_options.Timeout.TotalSeconds:0.#} s in vain for {description}. {DescribeShown()}"),
                    missing);
            }

            // The condition may be about something else than the screen, which signals nothing.
            await Task.WhenAny(changed, Task.Delay(left < PollInterval ? left : PollInterval, cancellationToken));
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    // As the user does it: the swipe or the back button, which the page may refuse (IPage.IsBackEnabled) or decide itself about
    // (OnBackButtonPressedAsync). It closes a dialog without an answer, a confirmation before its time is up, and a modal page.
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

    // As a tapped notification does: the page opens on the app's first one. The app's ILaunchRouteHandler decides.
    public abstract Task OpenRouteAsync(string route);

    // What is on the screen, a control a line. The exceptions of this class have it too.
    public string Describe()
    {
        return Read(() =>
        {
            var top = FindTop();
            return top is null ? "" : string.Concat(ShownChildren(top).Select(child => Describe(child, "")));
        });
    }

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

    // Sends an event as the watch does, and completes once the app has handled it.
    internal async Task UseAsync(UiNode node, string eventName, string? value)
    {
        var handlerId = Read(() =>
        {
            // The watch itself turns the tabs, whether the page binds the SelectedIndex or not.
            if (node.Type == "TabView" && eventName == "selected")
            {
                node.Attributes["SelectedIndex"] = value;
            }

            return node.Events[eventName];
        });
        await DispatchAsync(handlerId, eventName, value);
        Read(ThrowIfFailed);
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
        return top is not null && (node == top || Shown(top).Contains(node));
    }

    internal void ThrowIfFailed()
    {
        if (_options.ThrowsAppErrors && _errors.Count > 0)
        {
            throw new AppErrorException(_errors[0]);
        }
    }

    private protected abstract Task DispatchAsync(ulong eventHandlerId, string eventName, string? value);

    private protected void ApplyPatches(ReadOnlySpan<byte> patches)
    {
        lock (Lock)
        {
            _tree.ApplyBuffer(patches);
        }

        SignalChange();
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
        // A Section's header and footer are no controls, but can have some.
        var children = node.Children
            .SelectMany(child => child.Type is "SectionHeader" or "SectionFooter" ? child.Children : [child])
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

    private static string Describe(UiNode node, string indent)
    {
        var text = ControlQuery.TextOf(node);
        var footer = node.Type == "Section" ? ControlQuery.FooterOf(node) : "";
        return $"{indent}{node.Type}"
            + (text.Length == 0 ? "" : $" \"{text}\"")
            + (footer.Length == 0 ? "" : $" Footer=\"{footer}\"")
            + string.Concat(DescribedAttributes.Where(node.Attributes.ContainsKey).Select(name => $" {name}=\"{node.Attributes[name]}\""))
            + (node.Attributes.GetValueOrDefault("IsEnabled") == "false" ? " (disabled)" : "")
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
}
