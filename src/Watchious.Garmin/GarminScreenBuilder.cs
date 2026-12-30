using System.Globalization;

namespace Watchious.Garmin;

// Turns the app's top page into the rows of a Garmin menu, which is the one native control that every Garmin watch has, with and
// without a touchscreen. The ids of the rows come from the elements they show, so a row that the user selects while a newer screen
// is on its way still does what it said.
internal sealed class GarminScreenBuilder
{
    public const string BackId = "back";

    private const string UpSuffix = "+";
    private const string DownSuffix = "-";

    // They hold other controls, and have nothing of their own to show.
    private static readonly HashSet<string> Containers =
    [
        "NavigationStack", "Page", "Dialog", "VStack", "HStack", "ZStack", "Grid", "GridRow", "List", "ScrollView", "HorizontalScrollView", "SectionHeader",
        "SectionFooter", "Section", "TabView", "Tab", "ViewThatFits", "SwipeView", "Virtualize", "VirtualizeItem", "PickerGroup", "Card",
    ];

    // Only decoration, or what a menu has no place for: the buttons under a swiped row.
    private static readonly HashSet<string> Ignored = ["Spacer", "LeftItems", "RightItems", "SwipeItem", "Notification", "Wear.TimeText"];

    // Only their Description, where they have one. Of the Labels, those with a running time or a date.
    public static IReadOnlySet<string> WithoutRow { get; } = new HashSet<string>
    {
        "Apple.NowPlayingView", "Chart", "GraphicsView", "Image", "Label", "NativePart", "NativeView", "Shape",
    };

    private readonly List<GarminRow> _rows = [];
    private readonly Dictionary<string, GarminAction> _actions = [];
    private readonly Action<string> _onUnsupported;

    private GarminScreenBuilder(Action<string> onUnsupported)
    {
        _onUnsupported = onUnsupported;
    }

    // openPicker is the picker whose items the user looks at now. onUnsupported gets the type of a control that has no row.
    public static GarminScreen Build(GarminNode root, uint? openPicker, Action<string> onUnsupported)
    {
        var stack = root.Children.LastOrDefault(node => node.Type == "NavigationStack");
        var top = stack?.Children.LastOrDefault(node => node.Type is "Page" or "Dialog");
        if (stack is null || top is null)
        {
            return GarminScreen.Empty;
        }

        var picker = openPicker is null ? null : Descendants(top).FirstOrDefault(node => node.Id == openPicker && node.Type == "Picker");
        var builder = new GarminScreenBuilder(onUnsupported);
        if (picker is not null)
        {
            return builder.BuildPicker(picker);
        }

        return top.Type == "Dialog" ? builder.BuildDialog(top) : builder.BuildPage(stack, top);
    }

    private GarminScreen BuildPage(GarminNode stack, GarminNode page)
    {
        AddChildren(page, isEnabled: true);
        var pagesBelow = stack.Children.Count(node => node.Type == "Page") - 1;
        if (pagesBelow > 0)
        {
            var asksPage = page.Events.TryGetValue("backpressed", out var backPressed);
            if (asksPage)
            {
                _actions[BackId] = new GarminAction(backPressed, "backpressed");
            }
            else if (!page.IsNot("IsBackEnabled") && stack.Events.TryGetValue("back", out var back))
            {
                _actions[BackId] = new GarminAction(back, "back", pagesBelow.ToString(CultureInfo.InvariantCulture));
            }
        }

        return Finish(page, page.Attribute("Title"), canGoBack: pagesBelow > 0);
    }

    private GarminScreen BuildDialog(GarminNode dialog)
    {
        AddText(dialog.Attribute("Message"));
        AddChildren(dialog, isEnabled: true);
        if (dialog.Events.TryGetValue("dismissed", out var dismissed))
        {
            _actions[BackId] = new GarminAction(dismissed, "dismissed");
        }

        return Finish(dialog, dialog.Attribute("Title"), canGoBack: true);
    }

    private GarminScreen BuildPicker(GarminNode picker)
    {
        var selected = SelectedItem(picker, out var items);
        var isChangeable = picker.Events.TryGetValue("selected", out var handler);
        for (var index = 0; index < items.Length; index++)
        {
            var value = index.ToString(CultureInfo.InvariantCulture);
            AddRow(items[index], null, picker.Id + "." + value, isChangeable ? new GarminAction(handler, "selected", value) : null, isOn: index == selected);
        }

        return Finish(picker, picker.Attribute("Text"), canGoBack: true);
    }

    private GarminScreen Finish(GarminNode node, string? title, bool canGoBack)
    {
        return new GarminScreen(node.Id.ToString(CultureInfo.InvariantCulture), string.IsNullOrEmpty(title) ? null : title, canGoBack, _rows, _actions);
    }

    private void AddChildren(GarminNode node, bool isEnabled)
    {
        foreach (var child in node.Children)
        {
            Add(child, isEnabled);
        }
    }

    private void Add(GarminNode node, bool isEnabled)
    {
        if (node.IsNot("IsVisible") || Ignored.Contains(node.Type))
        {
            return;
        }

        isEnabled = isEnabled && !node.IsNot("IsEnabled");
        switch (node.Type)
        {
            case GarminNode.TextType:
                AddText(node.Text);
                break;
            case "Button":
            case "IconButton":
            case "ToolbarItem":
            case "NavigationLink":
                AddRow(NameOf(node), node.Attribute("SecondaryText") ?? node.Attribute("Value"), IdOf(node), ActionOf(node, "click", null, isEnabled));
                break;
            case "Toggle":
            case "CheckBox":
                var isOn = node.Is("IsOn") || node.Is("IsChecked");
                AddRow(NameOf(node), null, IdOf(node), ActionOf(node, "toggled", isOn ? "false" : "true", isEnabled), isOn);
                break;
            case "RadioButton":
                AddRow(NameOf(node), null, IdOf(node), ActionOf(node, "toggled", "true", isEnabled), node.Is("IsChecked"));
                break;
            case "Picker":
                var selected = SelectedItem(node, out var items);
                AddRow(NameOf(node), selected < 0 ? null : items[selected], IdOf(node), isEnabled ? GarminAction.OpenPicker(node.Id) : null);
                break;
            case "Stepper":
                AddValue(node);
                AddSteps(node, "Increment", "Minimum", "Maximum", isEnabled);
                break;
            case "Slider":
                AddValue(node);
                AddSteps(node, "Step", "Minimum", "Maximum", isEnabled);
                break;
            case "DigitalCrownRotation":
                AddChildren(node, isEnabled);
                AddSteps(node, "By", "From", "Through", isEnabled);
                break;
            case "Wear.CurvedText":
                AddText(node.Attribute("Text"));
                break;
            case "Gauge":
                AddRow(NameOf(node), node.Attribute("CurrentValueText") ?? node.Attribute("Value"));
                break;
            case "ProgressView":
                AddRow(NameOf(node), PercentOf(node.Attribute("Value")) ?? "…");
                break;
            case "LabeledContent":
                AddRow(NameOf(node), node.Attribute("Value") ?? JoinTexts(node.Children));
                break;
            case "TextField":
            case "Editor":
                AddRow(node.Attribute("Placeholder") ?? NameOf(node), node.Attribute("Text"));
                break;
            case "DatePicker":
            case "TimePicker":
            case "DurationPicker":
                AddRow(NameOf(node), node.Attribute("Date") ?? node.Attribute("Time") ?? SecondsOf(node.Attribute("Duration")));
                break;
            case "Label" when node.Children.Count > 0:
                AddRow(JoinTexts([node]), null, IdOf(node), TapOf(node, isEnabled));
                break;
            default:
                AddOther(node, isEnabled);
                break;
        }
    }

    private void AddOther(GarminNode node, bool isEnabled)
    {
        if (!Containers.Contains(node.Type))
        {
            // Such as a picture or a chart, whose description says what it shows.
            AddText(node.Attribute("Description"));
            _onUnsupported(node.Type);
            return;
        }

        var tap = TapOf(node, isEnabled);
        var isRow = tap is not null || node.Type is "Card" or "HStack" or "GridRow";
        if (isRow && !Descendants(node).Any(IsInteractive))
        {
            string?[] own = [node.Attribute("Title"), node.Attribute("Subtitle"), node.Attribute("Time")];
            var texts = own.Where(text => !string.IsNullOrEmpty(text)).Concat(Descendants(node).Select(ShownText).OfType<string>()).ToList();
            AddRow(texts.FirstOrDefault() ?? node.Attribute("Description"), texts.Count > 1 ? string.Join(" ", texts.Skip(1)) : null, IdOf(node), tap);
            return;
        }

        if (tap is not null)
        {
            AddRow(node.Attribute("Title") ?? node.Attribute("Description") ?? JoinTexts(node.Children), null, IdOf(node), tap);
        }
        else if (node.Type is "Tab" or "Card")
        {
            AddText(node.Attribute("Title"));
        }

        AddChildren(node, isEnabled);
    }

    private void AddValue(GarminNode node)
    {
        var name = JoinTexts(node.Children) ?? node.Attribute("Description");
        var value = node.Attribute("Value");
        AddRow(name ?? value, name is null ? null : value);
    }

    // A menu has no slider and no crown, so each direction gets a row of its own.
    private void AddSteps(GarminNode node, string stepName, string minimumName, string maximumName, bool isEnabled)
    {
        if (!isEnabled || !node.Events.TryGetValue("changed", out var handler))
        {
            return;
        }

        var current = NumberOf(node, "Value") ?? 0;
        var step = NumberOf(node, stepName) ?? 1;
        var minimum = NumberOf(node, minimumName) ?? double.MinValue;
        var maximum = NumberOf(node, maximumName) ?? double.MaxValue;
        AddStep("+", UpSuffix, current < maximum, Math.Min(current + step, maximum));
        AddStep("−", DownSuffix, current > minimum, Math.Max(current - step, minimum));

        void AddStep(string text, string suffix, bool isPossible, double next)
        {
            // Rounded, so that ten steps of 0.1 are 1 and not 0.99.
            var value = Math.Round(next, 10).ToString(CultureInfo.InvariantCulture);
            AddRow(text, null, IdOf(node) + suffix, isPossible ? new GarminAction(handler, "changed", value) : null);
        }
    }

    private void AddText(string? text)
    {
        AddRow(text);
    }

    private void AddRow(string? text, string? detail = null, string? id = null, GarminAction? action = null, bool? isOn = null)
    {
        if (string.IsNullOrWhiteSpace(text) && string.IsNullOrWhiteSpace(detail))
        {
            return;
        }

        if (action is not null && id is not null)
        {
            _actions[id] = action;
        }

        var hasText = !string.IsNullOrWhiteSpace(text);
        _rows.Add(new GarminRow(
            hasText ? text!.Trim() : detail!.Trim(),
            hasText && !string.IsNullOrWhiteSpace(detail) ? detail.Trim() : null,
            action is null ? null : id,
            isOn));
    }

    private static string IdOf(GarminNode node)
    {
        return node.Id.ToString(CultureInfo.InvariantCulture);
    }

    // An icon alone is no text, so its button says its name for VoiceOver and TalkBack, or that of the icon.
    private static string? NameOf(GarminNode node)
    {
        string?[] names = [node.Attribute("Text"), node.Attribute("Description"), node.Attribute("Icon"), node.Attribute("MaterialIcon"), node.Attribute("AppleSymbol")];
        return names.FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));
    }

    private static GarminAction? ActionOf(GarminNode node, string eventName, string? value, bool isEnabled)
    {
        return isEnabled && node.Events.TryGetValue(eventName, out var handler) ? new GarminAction(handler, eventName, value) : null;
    }

    private static GarminAction? TapOf(GarminNode node, bool isEnabled)
    {
        return ActionOf(node, "click", null, isEnabled) ?? ActionOf(node, "tapped", null, isEnabled);
    }

    private static bool IsInteractive(GarminNode node)
    {
        return node.Type is "Slider" or "Stepper" or "Picker" || node.Events.Keys.Any(name => name is "click" or "tapped" or "toggled" or "changed" or "selected");
    }

    private static string? JoinTexts(IEnumerable<GarminNode> nodes)
    {
        var texts = nodes.SelectMany(node => Descendants(node).Prepend(node)).Select(ShownText).OfType<string>();
        var joined = string.Join(" ", texts);
        return joined.Length == 0 ? null : joined;
    }

    // Of a Label as a whole, not of each text in it: the space in "@Count @Unit" is a text of its own.
    private static string? ShownText(GarminNode node)
    {
        var text = node.Type switch
        {
            "Label" => string.Concat(node.Children.Select(child => child.Text)),
            GarminNode.TextType when node.Parent?.Type != "Label" => node.Text,
            _ => null,
        };
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    // Without what is hidden.
    private static IEnumerable<GarminNode> Descendants(GarminNode node)
    {
        foreach (var child in node.Children.Where(child => !child.IsNot("IsVisible") && !Ignored.Contains(child.Type)))
        {
            yield return child;
            foreach (var descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }

    private static int SelectedItem(GarminNode picker, out string[] items)
    {
        items = string.IsNullOrEmpty(picker.Attribute("Items")) ? [] : picker.Attribute("Items")!.Split('\n');
        var isIndex = int.TryParse(picker.Attribute("SelectedIndex"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var index);
        return isIndex && index >= 0 && index < items.Length ? index : -1;
    }

    private static double? NumberOf(GarminNode node, string name)
    {
        return double.TryParse(node.Attribute(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    private static string? PercentOf(string? value)
    {
        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var part) ? part.ToString("P0", CultureInfo.CurrentCulture) : null;
    }

    private static string? SecondsOf(string? value)
    {
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds) ? TimeSpan.FromSeconds(seconds).ToString("c", CultureInfo.InvariantCulture) : null;
    }
}
