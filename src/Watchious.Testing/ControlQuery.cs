using System.Reflection;
using Watchious.Controls;
using Watchious.Controls.Shapes;

namespace Watchious.Testing;

// What a test looks for. A null says that any will do.
internal sealed class ControlQuery
{
    // A ScrollView with a horizontal Orientation.
    public const string HorizontalScrollView = "HorizontalScrollView";

    private static readonly Assembly Controls = typeof(View).Assembly;

    // What a user reads on a control, the first of which counts as its Text.
    private static readonly string[] TextAttributes = ["Text", "Title", "Header", "Message", "Placeholder"];

    // What an app's own NativeView or NativePart is likely to call it.
    private static readonly string[] NativeTextAttributes = ["Native.Text", "Native.Title", "Native.Label"];

    private readonly Type? _type;
    private readonly string? _text;
    private readonly string? _automationId;

    public ControlQuery(Type? type, string? text, string? automationId)
    {
        if (type is not null && type.Assembly != Controls && !type.IsSubclassOf(typeof(NativeView)) && !type.IsSubclassOf(typeof(NativePart)))
        {
            throw new ArgumentException($"{type.Name} is no control but a component of the app, which leaves nothing of its own on the screen. Look for a control in it, such as Button or Label.");
        }

        _type = type;
        _text = text;
        _automationId = automationId;
    }

    // Its name in Watchious.Controls.
    public static string TypeOf(UiNode node)
    {
        return node.Type == HorizontalScrollView ? nameof(ScrollView) : node.Type;
    }

    public static string TextOf(UiNode node)
    {
        return node.Type switch
        {
            "Label" => node.Content!.Trim(),
            "Section" => HeaderOf(node),
            _ => TextAttributesOf(node).Select(node.Attributes.GetValueOrDefault).FirstOrDefault(text => !string.IsNullOrEmpty(text)) ?? "",
        };
    }

    public static string HeaderOf(UiNode section)
    {
        return PartOf(section, "SectionHeader");
    }

    public static string FooterOf(UiNode section)
    {
        return PartOf(section, "SectionFooter");
    }

    public bool Matches(UiNode node)
    {
        return IsOfType(node)
            && (_text is null || HasText(node, _text))
            && (_automationId is null || node.Attributes.GetValueOrDefault("AutomationId") == _automationId);
    }

    public override string ToString()
    {
        return (_type?.Name ?? "control")
            + (_text is null ? "" : $" \"{_text}\"")
            + (_automationId is null ? "" : $" with the AutomationId \"{_automationId}\"");
    }

    private static bool HasText(UiNode node, string text)
    {
        return TextOf(node) == text
            || (node.Type == "Section" && FooterOf(node) == text)
            || node.Attributes.GetValueOrDefault("Description") == text
            || TextAttributesOf(node).Any(name => node.Attributes.GetValueOrDefault(name) == text);
    }

    private static string[] TextAttributesOf(UiNode node)
    {
        return node.Type is nameof(NativeView) or nameof(NativePart) ? NativeTextAttributes : TextAttributes;
    }

    // Either a text, or controls such as an Image and a Label.
    private static string PartOf(UiNode section, string type)
    {
        var part = section.Children.Find(child => child.Type == type);
        if (part is null)
        {
            return "";
        }

        var labels = part.Descendants().Where(node => node.Type == "Label").Select(TextOf);
        return string.Join(' ', part.Children.Where(child => child.Type == UiNode.TextType).Select(child => child.Text!.Trim()).Concat(labels).Where(text => text.Length > 0));
    }

    private bool IsOfType(UiNode node)
    {
        if (_type is null)
        {
            return node.Type != "Page";
        }

        // Virtualize<Message>: the tree doesn't say of what its items are.
        if (_type.IsGenericType)
        {
            return _type.Name.Split('`')[0] == node.Type;
        }

        // The tree says that it is one, but not which.
        if (_type == typeof(Shape) || _type.IsSubclassOf(typeof(Shape)))
        {
            return node.Type == nameof(Shape);
        }

        // "Label", and "Wear.TimeText", whose namespace is Wear itself. A page and a dialog are no controls.
        var type = Controls.GetType($"Watchious.Controls.{TypeOf(node)}") ?? Controls.GetType(TypeOf(node));
        return type is not null && (_type.IsAssignableFrom(type) || (_type.IsSubclassOf(type) && HasNativeName(node, _type)));
    }

    // Of an app's NativeView or NativePart.
    private static bool HasNativeName(UiNode node, Type type)
    {
        var property = node.Type == nameof(NativePart) ? "PartName" : "ViewName";
        var name = type.GetProperty(property, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(Activator.CreateInstance(type));
        return node.Attributes.GetValueOrDefault(property) == (string?)name;
    }
}
