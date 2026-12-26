namespace Watchious.Testing;

internal sealed class UiNode(uint id, string type)
{
    public const string TextType = "#text";

    public uint Id { get; } = id;

    public string Type { get; } = type;

    public Dictionary<string, string?> Attributes { get; } = [];

    public Dictionary<string, ulong> Events { get; } = [];

    public List<UiNode> Children { get; } = [];

    public string? Text { get; set; }

    public UiNode? Parent { get; set; }

    public bool IsBlankText => Type == TextType && string.IsNullOrWhiteSpace(Text);

    // The hosts skip blank text in layouts, as a browser collapses whitespace between blocks.
    public IEnumerable<UiNode> VisibleChildren => Children.Where(child => !child.IsBlankText);

    // What the hosts show: a Label joins its text, other controls show their Text attribute.
    public string? Content => Type switch
    {
        TextType => Text,
        "Label" => string.Concat(Children.Where(child => child.Type == TextType).Select(child => child.Text)),
        _ => Attributes.GetValueOrDefault("Text"),
    };

    public string? Attribute(string name)
    {
        return Attributes[name];
    }

    // Everything a host has of the node and what is in it, a node a line. The tests of the other hosts write it the same way
    // (GoldenFile).
    public string Describe(string indent = "")
    {
        var text = Text is null ? "" : $" {Quote(Text)}";
        var attributes = Attributes.Where(pair => pair.Value is not null).OrderBy(pair => pair.Key, StringComparer.Ordinal);
        var events = Events.OrderBy(pair => pair.Key, StringComparer.Ordinal);
        var line = $"{indent}{Id} {Type}{text}"
            + string.Concat(attributes.Select(pair => $" {pair.Key}={Quote(pair.Value!)}"))
            + string.Concat(events.Select(pair => $" @{pair.Key}={pair.Value}"));
        return line + "\n" + string.Concat(Children.Select(child => child.Describe(indent + "  ")));
    }

    public static string Escape(string text)
    {
        return text.Replace("\\", @"\\").Replace("\n", @"\n").Replace("\r", @"\r").Replace("\t", @"\t");
    }

    private static string Quote(string text)
    {
        return $"\"{Escape(text).Replace("\"", "\\\"")}\"";
    }

    public UiNode Single(string type)
    {
        return Descendants().Single(node => node.Type == type);
    }

    // From itself up to the root.
    public IEnumerable<UiNode> WithParents()
    {
        for (var node = this; node is not null; node = node.Parent)
        {
            yield return node;
        }
    }

    public IEnumerable<UiNode> Descendants()
    {
        foreach (var child in Children)
        {
            yield return child;
            foreach (var descendant in child.Descendants())
            {
                yield return descendant;
            }
        }
    }
}
