using Watchious.Protocol;

namespace Watchious.Garmin;

// The app's pages, as the renderer's patches describe them (PatchOperation).
internal sealed class GarminTree
{
    private readonly Dictionary<uint, GarminNode> _nodes = [];
    // Since a batch that failed, until the next Reset.
    private bool _isDamaged;

    public GarminTree()
    {
        _nodes.Add(Root.Id, Root);
    }

    public GarminNode Root { get; } = new(PatchProtocol.RootNodeId, "#root");

    public GarminNode? Find(uint id)
    {
        return _nodes.GetValueOrDefault(id);
    }

    public void Apply(ReadOnlySpan<byte> patches)
    {
        var needsReset = _isDamaged;
        _isDamaged = true;
        var reader = new PatchReader(patches);
        var hasPatch = reader.Read();
        if (needsReset && (!hasPatch || reader.Operation != PatchOperation.Reset))
        {
            throw new InvalidOperationException("An earlier batch failed, and the tree wasn't reset since.");
        }

        for (; hasPatch; hasPatch = reader.Read())
        {
            Apply(in reader);
        }

        _isDamaged = false;
    }

    private void Apply(in PatchReader patch)
    {
        switch (patch.Operation)
        {
            case PatchOperation.CreateElement:
                _nodes.Add(patch.NodeId, new GarminNode(patch.NodeId, patch.Name!));
                break;
            case PatchOperation.CreateText:
                _nodes.Add(patch.NodeId, new GarminNode(patch.NodeId, GarminNode.TextType) { Text = patch.Value });
                break;
            case PatchOperation.SetAttribute:
                _nodes[patch.NodeId].Attributes[patch.Name!] = patch.Value;
                break;
            case PatchOperation.RemoveAttribute:
                Require(_nodes[patch.NodeId].Attributes.Remove(patch.Name!), in patch);
                break;
            case PatchOperation.SetEvent:
                _nodes[patch.NodeId].Events[patch.Name!] = patch.EventHandlerId;
                break;
            case PatchOperation.RemoveEvent:
                Require(_nodes[patch.NodeId].Events.Remove(patch.Name!), in patch);
                break;
            case PatchOperation.SetText:
                var text = _nodes[patch.NodeId];
                Require(text.Type == GarminNode.TextType, in patch);
                text.Text = patch.Value;
                break;
            case PatchOperation.InsertChild:
                var child = _nodes[patch.ChildId];
                Require(child.Parent is null, in patch);
                child.Parent = _nodes[patch.NodeId];
                child.Parent.Children.Insert(patch.Index, child);
                break;
            case PatchOperation.RemoveChild:
                Forget(TakeChild(patch.NodeId, patch.Index));
                break;
            case PatchOperation.MoveChild:
                var moved = TakeChild(patch.NodeId, patch.Index);
                moved.Parent!.Children.Insert(patch.ToIndex, moved);
                break;
            case PatchOperation.Reset:
                _nodes.Clear();
                Root.Children.Clear();
                _nodes.Add(Root.Id, Root);
                break;
            default:
                throw new NotSupportedException($"The patch operation {patch.Operation} isn't supported.");
        }
    }

    // A batch that doesn't fit the tree is refused, and the renderer sends the whole page again.
    private static void Require(bool condition, in PatchReader patch)
    {
        if (!condition)
        {
            throw new InvalidOperationException($"The patch {patch.Operation} of the node {patch.NodeId} doesn't fit the page.");
        }
    }

    private GarminNode TakeChild(uint parentId, int index)
    {
        var siblings = _nodes[parentId].Children;
        var child = siblings[index];
        siblings.RemoveAt(index);
        return child;
    }

    private void Forget(GarminNode node)
    {
        _nodes.Remove(node.Id);
        node.Children.ForEach(Forget);
    }
}
