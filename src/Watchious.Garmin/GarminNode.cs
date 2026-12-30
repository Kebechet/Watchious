namespace Watchious.Garmin;

// An element or a text of the app's page.
internal sealed class GarminNode(uint id, string type)
{
    public const string TextType = "#text";

    public uint Id { get; } = id;

    public string Type { get; } = type;

    public string? Text { get; set; }

    public GarminNode? Parent { get; set; }

    public List<GarminNode> Children { get; } = [];

    public Dictionary<string, string?> Attributes { get; } = [];

    public Dictionary<string, ulong> Events { get; } = [];

    public string? Attribute(string name)
    {
        return Attributes.GetValueOrDefault(name);
    }

    public bool Is(string name)
    {
        return Attribute(name) == "true";
    }

    public bool IsNot(string name)
    {
        return Attribute(name) == "false";
    }
}
