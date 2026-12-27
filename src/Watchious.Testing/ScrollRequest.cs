using System.Globalization;

namespace Watchious.Testing;

// What the app has asked the watch to scroll to (ScrollRequests.cs), and the rows of a Virtualize that are on the screen then.
internal sealed record ScrollRequest(UiNode Node, string EventName, string Id)
{
    // As many as a watch shows, on both sides of the row in the middle.
    private const int RowsAround = 2;

    public UiNode? Virtualize { get; private init; }

    public string? ShownRows { get; private init; }

    public static IReadOnlyList<ScrollRequest> FindAll(UiNode node)
    {
        List<ScrollRequest> requests = [];
        AddAll(node, requests);
        return requests;
    }

    private static void AddAll(UiNode node, List<ScrollRequest> requests)
    {
        if (node.Attributes.GetValueOrDefault("ScrollIntoView") is not null)
        {
            requests.Add(new ScrollRequest(node, "scrolledintoview", IdOf(node, "ScrollIntoView")));
        }

        if (node.Attributes.GetValueOrDefault("ScrollTo") is not null)
        {
            var request = new ScrollRequest(node, "scrolledto", IdOf(node, "ScrollTo"));
            var place = node.Attributes["ScrollTo"]!.Split(' ')[2..];
            var (virtualize, row) = node.Type == "Virtualize" ? (node, new VirtualRows(node).IndexOf(int.Parse(place[1], CultureInfo.InvariantCulture))) : FindRow(node, place);
            requests.Add(virtualize is null ? request : request with { Virtualize = virtualize, ShownRows = RowsAt(virtualize, row) });
        }

        foreach (var child in node.Children)
        {
            AddAll(child, requests);
        }
    }

    private static string IdOf(UiNode node, string attribute)
    {
        return node.Attributes[attribute]!.Split(' ')[0];
    }

    // Null for the Virtualize where the row isn't in one.
    private static (UiNode? Virtualize, int Row) FindRow(UiNode list, string[] place)
    {
        var parts = Parts(list).ToList();
        var count = parts.Sum(CountOf);
        var left = place[0] switch
        {
            "Start" => 0,
            "End" => count - 1,
            _ => Math.Min(int.Parse(place[1], CultureInfo.InvariantCulture), count - 1),
        };
        foreach (var part in parts)
        {
            if (left < CountOf(part))
            {
                return (part.Type == "Virtualize" ? part : null, left);
            }

            left -= CountOf(part);
        }

        return (null, 0);
    }

    // The rows of a List one after the other, with a Virtualize for all of its own.
    private static IEnumerable<UiNode> Parts(UiNode node)
    {
        return node.Children
            .Where(child => child.Type is not (UiNode.TextType or "Spacer" or "SectionHeader" or "SectionFooter") && child.Attributes.GetValueOrDefault("IsVisible") != "false")
            .SelectMany(child => child.Type == "Section" ? Parts(child) : [child]);
    }

    private static int CountOf(UiNode part)
    {
        return part.Type == "Virtualize" ? new VirtualRows(part).Count : 1;
    }

    private static string RowsAt(UiNode virtualize, int row)
    {
        var last = new VirtualRows(virtualize).Count - 1;
        return string.Create(CultureInfo.InvariantCulture, $"{Math.Max(row - RowsAround, 0)} {Math.Min(row + RowsAround, last)}");
    }
}
