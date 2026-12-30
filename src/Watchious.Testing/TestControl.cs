using System.Globalization;
using Microsoft.AspNetCore.Components;
using Watchious.Controls;

namespace Watchious.Testing;

/// <summary>A control on the screen.</summary>
/// <remarks>
/// What it says is always the latest, also when the app has drawn it anew since it was found. Using it does what the user's
/// finger or the crown would: it fails on a control that is disabled, a placeholder or that the user has left behind.
/// </remarks>
public sealed class TestControl
{
    // They keep a tap to themselves, whatever they are in.
    private static readonly HashSet<string> TappableTypes =
        ["Button", "IconButton", "NavigationLink", "Toggle", "CheckBox", "RadioButton", "Picker", "DatePicker", "TimePicker", "DurationPicker", "Slider", "Stepper", "TextField", "Editor",
        "ToolbarItem", "SwipeItem"];

    // Of what a NativeViewAttributes sends.
    private const string NativePrefix = "Native.";

    // In which a SwipeView is still a row of the List around them.
    private static readonly HashSet<string> RowParentTypes = ["Section", "Virtualize", "VirtualizeItem"];

    private readonly WatchScreen _screen;
    private readonly UiNode _node;

    internal TestControl(WatchScreen screen, UiNode node)
    {
        _screen = screen;
        _node = node;
    }

    /// <summary>The control's name in Watchious.Controls: "Button", "Wear.CurvedText". A dialog is a "Dialog".</summary>
    public string Type => ControlQuery.TypeOf(_node);

    /// <summary>
    /// What the control shows: the text of a Label or a TextField, the Title of a Card, the Header of a Section.
    /// </summary>
    /// <remarks>
    /// Empty without one. What is next to it, such as a LabeledContent's Value and a Card's Subtitle, is in GetAttribute. A
    /// Label with a Date or a timer has its text from the watch, so it is empty here.
    /// </remarks>
    public string Text => _screen.Read(() => ControlQuery.TextOf(_node));

    /// <summary>Whether the control is still there for the user.</summary>
    public bool IsShown => _screen.Read(() => _screen.IsShown(_node));

    /// <summary>Whether the user can use the control. A control in a disabled one is disabled too.</summary>
    public bool IsEnabled => _screen.Read(() => !_node.WithParents().Any(node => node.Attributes.GetValueOrDefault("IsEnabled") == "false"));

    /// <summary>
    /// Whether grey shapes stand for the control while the page loads. A control in a placeholder is one too.
    /// </summary>
    public bool IsPlaceholder => _screen.Read(() => _node.WithParents().Any(node => node.Attributes.GetValueOrDefault("IsPlaceholder") == "true"));

    /// <summary>Whether a Toggle is on.</summary>
    public bool IsOn => Required("IsOn") == "true";

    /// <summary>Whether a CheckBox is checked, or a RadioButton chosen.</summary>
    public bool IsChecked => Required("IsChecked") == "true";

    /// <summary>Whether the crown turns this Slider, Stepper, DigitalCrownRotation or Picker, as far as the app has asked for it or knows it.</summary>
    public bool IsFocused => GetAttribute("IsFocused") == "true";

    /// <summary>The value of a Slider, Stepper, DigitalCrownRotation, Gauge or ProgressView.</summary>
    public double Value => double.Parse(Required("Value"), CultureInfo.InvariantCulture);

    /// <summary>The place of a Picker's item or of a TabView's tab, from 0.</summary>
    public int SelectedIndex => int.Parse(Required("SelectedIndex"), CultureInfo.InvariantCulture);

    /// <summary>The text of a Picker's item.</summary>
    public string SelectedItem => Required("Items").Split('\n')[SelectedIndex];

    /// <summary>The date of a DatePicker.</summary>
    public DateOnly Date => ProtocolValue.TryParseDate(Required("Date"), out var date) ? date : throw new FormatException($"{this} has no date.");

    /// <summary>The time of a TimePicker.</summary>
    public TimeOnly Time => ProtocolValue.TryParseTime(Required("Time"), out var time) ? time : throw new FormatException($"{this} has no time.");

    /// <summary>The duration of a DurationPicker.</summary>
    public TimeSpan Duration => TimeSpan.FromSeconds(int.Parse(Required("Duration"), CultureInfo.InvariantCulture));

    /// <summary>Anything else as it goes to the watch.</summary>
    /// <param name="name">Its name on the control: "Style", "MaxLength".</param>
    /// <returns>The value as a text. Null when it has the default value.</returns>
    public string? GetAttribute(string name)
    {
        return _screen.Read(() => _node.Attributes.GetValueOrDefault(name));
    }

    /// <summary>Finds a control in this one, such as in a Card or a Section. Like WatchScreen's Find.</summary>
    /// <typeparam name="TControl">The kind of control.</typeparam>
    /// <param name="text">The text that it shows.</param>
    /// <param name="automationId">Its AutomationId.</param>
    /// <returns>The control.</returns>
    /// <exception cref="ControlNotFoundException">There is none, or more than one.</exception>
    public TestControl Find<TControl>(string? text = null, string? automationId = null)
        where TControl : IComponent
    {
        return _screen.FindOne(new ControlQuery(typeof(TControl), text, automationId), _node);
    }

    /// <summary>Finds a control of any kind in this one.</summary>
    /// <param name="text">The text that it shows.</param>
    /// <param name="automationId">Its AutomationId.</param>
    /// <returns>The control.</returns>
    /// <exception cref="ControlNotFoundException">There is none, or more than one.</exception>
    public TestControl Find(string? text = null, string? automationId = null)
    {
        return _screen.FindOne(new ControlQuery(null, text, automationId), _node);
    }

    /// <summary>Finds the controls of a kind in this one.</summary>
    /// <typeparam name="TControl">The kind of control.</typeparam>
    /// <param name="text">The text that they show.</param>
    /// <param name="automationId">Their AutomationId.</param>
    /// <returns>The controls, from top to bottom. Empty when there is none.</returns>
    public IReadOnlyList<TestControl> FindAll<TControl>(string? text = null, string? automationId = null)
        where TControl : IComponent
    {
        return _screen.FindAll(new ControlQuery(typeof(TControl), text, automationId), _node);
    }

    /// <summary>Finds controls of any kind in this one.</summary>
    /// <param name="text">The text that they show.</param>
    /// <param name="automationId">Their AutomationId.</param>
    /// <returns>The controls, from top to bottom. Empty when there is none.</returns>
    public IReadOnlyList<TestControl> FindAll(string? text = null, string? automationId = null)
    {
        return _screen.FindAll(new ControlQuery(null, text, automationId), _node);
    }

    /// <summary>
    /// Presses a button, opens a link, switches a Toggle or a CheckBox, chooses a RadioButton, or calls the OnTapped of the control or of
    /// the closest one that it is in. On a CheckBox or RadioButton with an OnClick it taps the text: there is CheckAsync for the rest.
    /// </summary>
    /// <param name="numberOfTaps">2 for a double tap.</param>
    /// <returns>
    /// Completes once the app has handled it: its handler has ended, or waits for something, such as the answer to a dialog.
    /// For what comes after that, there is WatchScreen.WaitForAsync.
    /// </returns>
    public async Task TapAsync(int numberOfTaps = 1)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(numberOfTaps, 1);
        var (node, name) = FindListener(node =>
        {
            if (node.Events.ContainsKey("click"))
            {
                return "click";
            }

            if (node.Events.ContainsKey("toggled"))
            {
                return "toggled";
            }

            if (TappableTypes.Contains(node.Type))
            {
                throw new InvalidOperationException($"A tap on {Describe(node)} does nothing in a test.{HintFor(node.Type)}");
            }

            return node.Events.ContainsKey("tapped") ? "tapped" : null;
        }, "a tap");
        if (name == "tapped")
        {
            var requiredTaps = node.Attributes.GetValueOrDefault("NumberOfTapsRequired") ?? "1";
            if (requiredTaps != numberOfTaps.ToString(CultureInfo.InvariantCulture))
            {
                throw new InvalidOperationException($"{Describe(node)} needs TapAsync({requiredTaps}).");
            }

            await _screen.UseAsync(node, name, null);
            return;
        }

        for (var tap = 0; tap < numberOfTaps; tap++)
        {
            await (name == "toggled" ? ToggleAsync(node) : _screen.UseAsync(node, name, null));
        }
    }

    /// <summary>Taps the box of a CheckBox or the circle of a RadioButton, which does the same as a tap on a row without an OnClick.</summary>
    /// <returns>Completes once the app has handled it.</returns>
    public Task CheckAsync()
    {
        var (node, _) = FindListener(node => node.Type is "CheckBox" or "RadioButton" ? "toggled" : null, "a tap on its box");
        return ToggleAsync(node);
    }

    /// <summary>Calls the OnLongPressed of the control or of the closest one that it is in.</summary>
    /// <returns>Completes once the app has handled it.</returns>
    public Task LongPressAsync()
    {
        var (node, name) = FindListener(node => node.Events.ContainsKey("longpressed") ? "longpressed" : null, "a long press");
        return _screen.UseAsync(node, name, null);
    }

    /// <summary>
    /// Turns the tabs of a TabView, or calls the OnSwiped of the control or of the closest one that it is in. To go back, there
    /// is WatchScreen.GoBackAsync.
    /// </summary>
    /// <param name="direction">Where the finger goes.</param>
    /// <returns>Completes once the app has handled it.</returns>
    public Task SwipeAsync(SwipeDirection direction)
    {
        var isVertical = direction is SwipeDirection.Up or SwipeDirection.Down;
        var (node, name) = FindListener(node =>
        {
            if (isVertical ? node.Type is "List" or "ScrollView" : node.Type == ControlQuery.HorizontalScrollView)
            {
                throw new InvalidOperationException($"A swipe {direction} only scrolls the {ControlQuery.TypeOf(node)}. A test sees all that is in it without scrolling, but for the rows of a Virtualize, which ScrollToAsync finds.");
            }

            if (node.Type == "TabView" && isVertical == (node.Attributes.GetValueOrDefault("Style") != "HorizontalPage"))
            {
                return "selected";
            }

            return node.Events.ContainsKey("swiped") ? "swiped" : null;
        }, $"a swipe {direction}");
        if (name == "swiped")
        {
            return _screen.UseAsync(node, name, direction.ToString());
        }

        var tabs = new TestControl(_screen, node);
        return tabs.SelectAsync(tabs.SelectedIndex + (direction is SwipeDirection.Up or SwipeDirection.Left ? 1 : -1));
    }

    /// <summary>Pulls the List down that the control is in, or the List itself, so that it loads its rows again.</summary>
    /// <returns>Completes once the app has handled it.</returns>
    public Task PullToRefreshAsync()
    {
        var (node, name) = FindListener(node => node.Events.ContainsKey("refreshing") ? "refreshing" : null, "a pull down");
        return _screen.UseAsync(node, name, null);
    }

    /// <summary>Swipes the List's row that the control is in to the side, and taps one of the actions of its SwipeView.</summary>
    /// <param name="text">The action's text: "Delete".</param>
    /// <returns>Completes once the app has handled it.</returns>
    /// <exception cref="ControlNotFoundException">The row has no such action.</exception>
    public Task InvokeSwipeItemAsync(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var swipeView = _screen.Read(() =>
        {
            _screen.ThrowIfFailed();
            var view = _node.WithParents().FirstOrDefault(node => node.Type == "SwipeView")
                ?? throw new InvalidOperationException($"{Describe(_node)} is in no SwipeView.");
            if (view.WithParents().Skip(1).First(node => !RowParentTypes.Contains(node.Type)).Type != "List")
            {
                throw new InvalidOperationException($"The SwipeView of {Describe(_node)} is in no List, so a swipe shows no actions.");
            }

            return view;
        });
        if (IsPlaceholder)
        {
            throw new InvalidOperationException($"{this} is a placeholder, so a swipe shows no actions.");
        }

        return _screen.FindOne(new ControlQuery(typeof(SwipeItem), text, null), swipeView).TapAsync();
    }

    /// <summary>
    /// Writes a new text into a TextField or an Editor instead of the one that is there, and confirms it. As on a watch, what
    /// is longer than the MaxLength is cut off.
    /// </summary>
    /// <param name="text">The new text.</param>
    /// <returns>Completes once the app has handled it.</returns>
    public async Task EnterTextAsync(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        RequireUsable("TextField", "Editor");
        if (GetAttribute("IsReadOnly") == "true")
        {
            throw new InvalidOperationException($"{this} is read-only.");
        }

        var maxLength = GetAttribute("MaxLength") is null ? int.MaxValue : int.Parse(Required("MaxLength"), CultureInfo.InvariantCulture);
        await _screen.UseAsync(_node, "changed", text[..Math.Min(text.Length, maxLength)]);
        if (_screen.Read(() => _node.Events.ContainsKey("completed") && _screen.IsShown(_node)))
        {
            await _screen.UseAsync(_node, "completed", null);
        }
    }

    /// <summary>Touches a Slider, a Stepper, a DigitalCrownRotation or a Picker, which gives it the crown, and takes it from the one that has it.</summary>
    /// <returns>Completes once the app has handled it.</returns>
    public async Task FocusAsync()
    {
        RequireUsable("Slider", "Stepper", "DigitalCrownRotation", "Picker");
        var before = _screen.Read(() => _node.WithParents().Last(node => node.Type is "Page").Descendants()
            .Where(node => node != _node && node.Attributes.GetValueOrDefault("IsFocused") == "true").ToArray());
        foreach (var node in before)
        {
            await _screen.UseAsync(node, "focuschanged", ProtocolValue.Of(false));
        }

        await _screen.UseAsync(_node, "focuschanged", ProtocolValue.Of(true));
    }

    /// <summary>Moves a Slider, a Stepper or a DigitalCrownRotation. The crown rests after it.</summary>
    /// <param name="value">The new value.</param>
    /// <returns>Completes once the app has handled it.</returns>
    public async Task SetValueAsync(double value)
    {
        RequireUsable("Slider", "Stepper", "DigitalCrownRotation");
        var isCrown = Type == "DigitalCrownRotation";
        var smallest = double.Parse(Required(isCrown ? "From" : "Minimum"), CultureInfo.InvariantCulture);
        var largest = double.Parse(Required(isCrown ? "Through" : "Maximum"), CultureInfo.InvariantCulture);
        if (!(value >= smallest && value <= largest))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, string.Create(CultureInfo.InvariantCulture, $"{this} goes from {smallest} to {largest}."));
        }

        await _screen.UseAsync(_node, "changed", ProtocolValue.Of(value));
        if (_screen.Read(() => _node.Events.ContainsKey("idle") && _screen.IsShown(_node)))
        {
            await _screen.UseAsync(_node, "idle", null);
        }
    }

    /// <summary>Turns a Picker to an item, or a TabView to a tab.</summary>
    /// <param name="index">Its place, from 0.</param>
    /// <returns>Completes once the app has handled it.</returns>
    public Task SelectAsync(int index)
    {
        RequireUsable("Picker", "TabView");
        var count = Type == "Picker" ? Required("Items").Split('\n').Length : _screen.Read(() => _node.Children.Count(child => child.Type == "Tab"));
        if (index < 0 || index >= count)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, $"{this} has {count} {(Type == "Picker" ? "items" : "tabs")}.");
        }

        return _screen.UseAsync(_node, "selected", index.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Turns a Picker to one of its Items.</summary>
    /// <param name="item">The item's text.</param>
    /// <returns>Completes once the app has handled it.</returns>
    public Task SelectAsync(string item)
    {
        RequireUsable("Picker");
        var index = Array.IndexOf(Required("Items").Split('\n'), item);
        return index >= 0
            ? SelectAsync(index)
            : throw new ArgumentException($"{this} has no item \"{item}\", but: {Required("Items").ReplaceLineEndings(", ")}.", nameof(item));
    }

    /// <summary>Chooses a date in a DatePicker.</summary>
    /// <param name="date">Not outside of its MinimumDate and MaximumDate.</param>
    /// <returns>Completes once the app has handled it.</returns>
    public Task SelectAsync(DateOnly date)
    {
        RequireUsable("DatePicker");
        var value = ProtocolValue.Of(date);
        var earliest = Required("MinimumDate");
        var latest = Required("MaximumDate");
        // As texts they have the same order as the dates.
        return string.CompareOrdinal(value, earliest) >= 0 && string.CompareOrdinal(value, latest) <= 0
            ? _screen.UseAsync(_node, "selected", value)
            : throw new ArgumentOutOfRangeException(nameof(date), value, $"{this} goes from {earliest} to {latest}.");
    }

    /// <summary>Chooses a time in a TimePicker.</summary>
    /// <param name="time">With seconds only if the picker shows them.</param>
    /// <returns>Completes once the app has handled it.</returns>
    public Task SelectAsync(TimeOnly time)
    {
        RequireUsable("TimePicker");
        var hasSeconds = time.Ticks % TimeSpan.TicksPerMinute != 0;
        return !hasSeconds || GetAttribute("ShowsSeconds") == "true"
            ? _screen.UseAsync(_node, "selected", ProtocolValue.Of(time))
            : throw new ArgumentException($"{this} has no seconds: it needs ShowsSeconds.", nameof(time));
    }

    /// <summary>Chooses a duration in a DurationPicker.</summary>
    /// <param name="duration">One that its Units can show.</param>
    /// <returns>Completes once the app has handled it.</returns>
    public Task SelectAsync(TimeSpan duration)
    {
        RequireUsable("DurationPicker");
        var units = Enum.Parse<DurationUnits>(Required("Units"));
        var step = units == DurationUnits.HoursMinutes ? TimeSpan.FromMinutes(1) : TimeSpan.FromSeconds(1);
        var end = units == DurationUnits.MinutesSeconds ? TimeSpan.FromHours(1) : TimeSpan.FromHours(100);
        return duration >= TimeSpan.Zero && duration < end && duration.Ticks % step.Ticks == 0
            ? _screen.UseAsync(_node, "selected", ProtocolValue.Of((int)duration.TotalSeconds))
            : throw new ArgumentOutOfRangeException(nameof(duration), duration, $"{this} has {units}.");
    }

    /// <summary>
    /// Raises an event of a NativeView or of one of its parts, as the SwiftUI view and the composable do. A test has neither, so it says
    /// itself what the user did there, such as a tap on a pin.
    /// </summary>
    /// <param name="name">The event's name, as the control gave it to AddEvent.</param>
    /// <param name="value">What the native view would send with it.</param>
    /// <returns>Completes once the app has handled it.</returns>
    /// <exception cref="InvalidOperationException">Nothing listens to the event, or the user can't use the control.</exception>
    public Task RaiseNativeEventAsync(string name, string? value = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        RequireUsable("NativeView", "NativePart");
        var eventName = NativePrefix + name;
        _screen.Read(() =>
        {
            if (!_node.Events.ContainsKey(eventName))
            {
                var others = _node.Events.Keys.Where(key => key.StartsWith(NativePrefix, StringComparison.Ordinal)).Select(key => key[NativePrefix.Length..]).ToArray();
                throw new InvalidOperationException($"Nothing listens to the event \"{name}\" of {Describe(_node)}{(others.Length == 0 ? "" : $", only to: {string.Join(", ", others)}")}.");
            }
        });
        return _screen.UseAsync(_node, eventName, value);
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return _screen.Read(() => Describe(_node));
    }

    private static string Describe(UiNode node)
    {
        var text = ControlQuery.TextOf(node);
        var name = text.Length > 0 ? text : node.Attributes.GetValueOrDefault("Description");
        return name is null ? node.Type : $"{node.Type} \"{name}\"";
    }

    private Task ToggleAsync(UiNode node)
    {
        var isOn = _screen.Read(() => node.Attributes.GetValueOrDefault("IsOn") ?? node.Attributes.GetValueOrDefault("IsChecked")) == "true";
        // The user can't take the choice of a RadioButton back.
        return _screen.UseAsync(node, "toggled", ProtocolValue.Of(!isOn || node.Type == "RadioButton"));
    }

    private static string HintFor(string type)
    {
        return type switch
        {
            "TextField" or "Editor" => " Use EnterTextAsync.",
            "Slider" or "Stepper" => " Use SetValueAsync.",
            "Picker" or "DatePicker" or "TimePicker" or "DurationPicker" => " Use SelectAsync.",
            _ => " It has no handler.",
        };
    }

    // The control or the closest one around it that the predicate has an event name for.
    private (UiNode Node, string Name) FindListener(Func<UiNode, string?> findEvent, string gesture)
    {
        return _screen.Read(() =>
        {
            ThrowIfUnusable();
            foreach (var node in _node.WithParents().TakeWhile(node => node.Type is not ("Page" or "Dialog" or "Notification")))
            {
                var name = findEvent(node);
                if (name is not null)
                {
                    return (node, name);
                }
            }

            throw new InvalidOperationException($"Nothing listens to {gesture} on {Describe(_node)}, nor on what it is in.");
        });
    }

    private void RequireUsable(params string[] types)
    {
        _screen.Read(() =>
        {
            if (!types.Contains(_node.Type))
            {
                throw new InvalidOperationException($"{Describe(_node)} can't do this, only a {string.Join(" or ", types)}.");
            }

            ThrowIfUnusable();
        });
    }

    private void ThrowIfUnusable()
    {
        _screen.ThrowIfFailed();
        if (!_screen.IsShown(_node))
        {
            throw new InvalidOperationException($"{Describe(_node)} is no longer on the screen.");
        }

        if (!IsEnabled)
        {
            throw new InvalidOperationException($"{Describe(_node)} is disabled.");
        }

        if (IsPlaceholder)
        {
            throw new InvalidOperationException($"{Describe(_node)} is a placeholder, which nobody can use.");
        }

        if (_node.WithParents().Any(node => node.Type == "Notification" && node.Attributes.GetValueOrDefault("IsInteractive") != "true"))
        {
            throw new InvalidOperationException(
                $"{Describe(_node)} is in a notification whose view only shows something. Add it with isInteractive: true (WatchiousAppBuilder.AddNotificationView).");
        }
    }

    private string Required(string name)
    {
        return GetAttribute(name) ?? throw new InvalidOperationException($"{this} has no {name}.");
    }
}
