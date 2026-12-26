using Microsoft.AspNetCore.Components.RenderTree;
using Watchious.Protocol;

namespace Watchious;

// Turns Blazor's render batches into patches (see PatchOperation) by mirroring what the native host holds.
// Blazor's edits address a node by its position among the frames of one component, but the host has only
// elements and text, and a component's nodes sit directly in the element around the component. This is the job
// Blazor's browser renderer does with its "logical elements": here the mirror keeps the components, and every
// edit is translated to the host position it lands on.
internal sealed class NativeTree
{
    private const string EventAttributePrefix = "on";

    private readonly ElementNode _root = new(PatchProtocol.RootNodeId, "");
    private readonly Dictionary<int, ComponentNode> _components = [];
    private readonly List<(int From, int To)> _permutation = [];
    // Every handler id the host may still send, by its element: a replaced one too, until Blazor disposes it.
    private readonly Dictionary<ulong, ElementNode> _eventElements = [];
    private uint _lastNodeId = PatchProtocol.RootNodeId;

    // See WatchiousRenderer.TextElementTypes.
    public IReadOnlyCollection<string> TextElementTypes { get; set; } = [];

    public void AddRootComponent(int componentId)
    {
        var component = new ComponentNode();
        _root.Insert(_root.Children.Count, component);
        _components.Add(componentId, component);
    }

    // Whether the element of the event sits in an element of one of the given types that a later sibling of these types covers,
    // as a page under the top one of a navigation stack.
    public bool IsCovered(ulong eventHandlerId, IReadOnlyCollection<string> elementTypes)
    {
        Container? node = _eventElements.GetValueOrDefault(eventHandlerId);
        for (; node is not null; node = node.Parent)
        {
            if (node is ElementNode element && elementTypes.Contains(element.Type) && HasLaterHostSibling(element, elementTypes))
            {
                return true;
            }
        }

        return false;
    }

    // Handler ids Blazor has disposed. Blazor keeps a replaced one working until the host shows the batch that replaced
    // it (WatchiousRenderer.UpdateDisplayAsync), and a stale tap from a covered page can carry such an id: a list row
    // whose OnClick is a new lambda after every render gets a new id, while the host still shows the old one.
    public void ForgetEventHandlers(IEnumerable<ulong> eventHandlerIds)
    {
        foreach (var eventHandlerId in eventHandlerIds)
        {
            _eventElements.Remove(eventHandlerId);
        }
    }

    // The whole tree, for a host whose own is damaged. With the node ids and event handler ids it already had, so the
    // controls keep their native state, such as the scroll position, and the taps on their way still find their handlers.
    public void WriteAll(PatchWriter writer)
    {
        writer.Reset();
        WriteChildren(_root, writer);
    }

    public void Apply(in RenderBatch batch, PatchWriter writer)
    {
        var referenceFrames = batch.ReferenceFrames.Array;
        for (var index = 0; index < batch.UpdatedComponents.Count; index++)
        {
            ApplyDiff(in batch.UpdatedComponents.Array[index], referenceFrames, writer);
        }

        for (var index = 0; index < batch.DisposedComponentIDs.Count; index++)
        {
            _components.Remove(batch.DisposedComponentIDs.Array[index]);
        }
    }

    private void ApplyDiff(in RenderTreeDiff diff, RenderTreeFrame[] referenceFrames, PatchWriter writer)
    {
        if (!_components.TryGetValue(diff.ComponentId, out var component))
        {
            throw new InvalidOperationException($"Component {diff.ComponentId} rendered before its parent placed it.");
        }

        Container parent = component;
        var edits = diff.Edits;
        for (var index = 0; index < edits.Count; index++)
        {
            ref var edit = ref edits.Array[edits.Offset + index];
            switch (edit.Type)
            {
                case RenderTreeEditType.PrependFrame:
                    var node = CreateNode(referenceFrames, edit.ReferenceFrameIndex, writer);
                    Attach(parent, edit.SiblingIndex, node, writer);
                    break;
                case RenderTreeEditType.RemoveFrame:
                    Detach(parent, edit.SiblingIndex, writer);
                    break;
                case RenderTreeEditType.SetAttribute:
                    SetAttribute(ElementAt(parent, edit.SiblingIndex), referenceFrames[edit.ReferenceFrameIndex], writer);
                    break;
                case RenderTreeEditType.RemoveAttribute:
                    RemoveAttribute(ElementAt(parent, edit.SiblingIndex), edit.RemovedAttributeName!, writer);
                    break;
                case RenderTreeEditType.UpdateText:
                    SetText(parent, edit.SiblingIndex, referenceFrames[edit.ReferenceFrameIndex].TextContent, writer);
                    break;
                case RenderTreeEditType.UpdateMarkup:
                    SetText(parent, edit.SiblingIndex, referenceFrames[edit.ReferenceFrameIndex].MarkupContent, writer);
                    break;
                case RenderTreeEditType.StepIn:
                    parent = ElementAt(parent, edit.SiblingIndex);
                    break;
                case RenderTreeEditType.StepOut:
                    parent = parent.Parent ?? throw new InvalidOperationException("A render diff stepped out of the root.");
                    break;
                case RenderTreeEditType.PermutationListEntry:
                    _permutation.Add((edit.SiblingIndex, edit.MoveToSiblingIndex));
                    break;
                case RenderTreeEditType.PermutationListEnd:
                    Permute(parent, writer);
                    _permutation.Clear();
                    break;
                default:
                    throw new NotSupportedException($"Render tree edit {edit.Type} isn't supported.");
            }
        }
    }

    private Node CreateNode(RenderTreeFrame[] frames, int frameIndex, PatchWriter writer)
    {
        ref var frame = ref frames[frameIndex];
        switch (frame.FrameType)
        {
            case RenderTreeFrameType.Element:
                return CreateElement(frames, frameIndex, writer);
            case RenderTreeFrameType.Text:
                return new TextNode(++_lastNodeId, frame.TextContent);
            case RenderTreeFrameType.Markup:
                return new TextNode(++_lastNodeId, frame.MarkupContent);
            case RenderTreeFrameType.Component:
                // Its content arrives in the component's own diff, later in the same batch.
                var component = new ComponentNode();
                _components.Add(frame.ComponentId, component);
                return component;
            default:
                throw new InvalidOperationException($"A {frame.FrameType} frame can't be placed in the tree.");
        }
    }

    private ElementNode CreateElement(RenderTreeFrame[] frames, int elementIndex, PatchWriter writer)
    {
        ref var frame = ref frames[elementIndex];
        var element = new ElementNode(++_lastNodeId, frame.ElementName);
        writer.CreateElement(element.Id, frame.ElementName);

        var end = elementIndex + frame.ElementSubtreeLength;
        var index = elementIndex + 1;
        for (; index < end && frames[index].FrameType == RenderTreeFrameType.Attribute; index++)
        {
            SetAttribute(element, frames[index], writer);
        }

        AddChildren(element, frames, index, end, writer);
        return element;
    }

    private void SetText(Container parent, int childIndex, string text, PatchWriter writer)
    {
        var node = TextAt(parent, childIndex);
        node.Text = text;
        var isShown = IsShown(text, parent);
        if (isShown && node.IsInHost)
        {
            writer.SetText(node.Id, text);
        }
        else if (isShown != node.IsInHost)
        {
            var (host, hostIndex) = HostPosition(parent, childIndex);
            node.IsInHost = isShown;
            parent.OnHostNodesAddedTo(node, isShown ? 1 : -1);
            if (isShown)
            {
                writer.CreateText(node.Id, text);
                writer.InsertChild(host.Id, hostIndex, node.Id);
            }
            else
            {
                writer.RemoveChild(host.Id, hostIndex);
            }
        }
    }

    // Razor keeps the line breaks between two controls as text. Only where text is joined does blank text make a difference.
    private bool IsShown(string text, Container parent)
    {
        return !string.IsNullOrWhiteSpace(text) || TextElementTypes.Contains(HostElement(parent)?.Type);
    }

    private static void WriteChildren(ElementNode element, PatchWriter writer)
    {
        var index = 0;
        foreach (var child in HostChildren(element))
        {
            writer.InsertChild(element.Id, index++, Write(child, writer));
        }
    }

    private static uint Write(Node node, PatchWriter writer)
    {
        if (node is TextNode text)
        {
            writer.CreateText(text.Id, text.Text);
            return text.Id;
        }

        var element = (ElementNode)node;
        writer.CreateElement(element.Id, element.Type);
        foreach (var (name, value) in element.Attributes)
        {
            writer.SetAttribute(element.Id, name, value);
        }

        foreach (var (name, eventHandlerId) in element.Events)
        {
            writer.SetEvent(element.Id, ToEventName(name), eventHandlerId);
        }

        WriteChildren(element, writer);
        return element.Id;
    }

    // Children are attached while the element is still detached, so it reaches the host's tree complete.
    private void AddChildren(ElementNode element, RenderTreeFrame[] frames, int start, int end, PatchWriter writer)
    {
        var index = start;
        while (index < end)
        {
            ref var frame = ref frames[index];
            switch (frame.FrameType)
            {
                case RenderTreeFrameType.Region:
                    AddChildren(element, frames, index + 1, index + frame.RegionSubtreeLength, writer);
                    index += frame.RegionSubtreeLength;
                    break;
                case RenderTreeFrameType.Element:
                    Attach(element, element.Children.Count, CreateNode(frames, index, writer), writer);
                    index += frame.ElementSubtreeLength;
                    break;
                case RenderTreeFrameType.Component:
                    Attach(element, element.Children.Count, CreateNode(frames, index, writer), writer);
                    index += frame.ComponentSubtreeLength;
                    break;
                case RenderTreeFrameType.Text:
                case RenderTreeFrameType.Markup:
                    Attach(element, element.Children.Count, CreateNode(frames, index, writer), writer);
                    index++;
                    break;
                default:
                    index++;
                    break;
            }
        }
    }

    private void Attach(Container parent, int childIndex, Node node, PatchWriter writer)
    {
        if (node is TextNode text)
        {
            text.IsInHost = IsShown(text.Text, parent);
            if (text.IsInHost)
            {
                writer.CreateText(text.Id, text.Text);
            }
        }

        parent.Insert(childIndex, node);
        var (host, hostIndex) = HostPosition(parent, childIndex);
        foreach (var hostNodeId in HostNodeIds(node))
        {
            writer.InsertChild(host.Id, hostIndex++, hostNodeId);
        }
    }

    private static void Detach(Container parent, int childIndex, PatchWriter writer)
    {
        var node = parent.Children[childIndex];
        var (host, hostIndex) = HostPosition(parent, childIndex);
        for (var count = node.HostNodeCount; count > 0; count--)
        {
            writer.RemoveChild(host.Id, hostIndex);
        }

        parent.RemoveAt(childIndex);
    }

    // A permutation moves each child from its old position to its new one in one step (new[to] = old[from]).
    private void Permute(Container parent, PatchWriter writer)
    {
        var original = new Dictionary<uint, int>();
        foreach (var id in parent.Children.SelectMany(HostNodeIds))
        {
            original.Add(id, original.Count);
        }

        parent.Permute(_permutation);

        // The host moves one node after the other to its new place, so the ones that are still to be moved keep their order.
        var (host, start) = HostPosition(parent, 0);
        var moved = new PositionSet(original.Count);
        var index = 0;
        foreach (var id in parent.Children.SelectMany(HostNodeIds))
        {
            var position = original[id];
            var nodesBetween = position - moved.CountBefore(position);
            if (nodesBetween > 0)
            {
                writer.MoveChild(host.Id, start + index + nodesBetween, start + index);
            }

            moved.Add(position);
            index++;
        }
    }

    private void SetAttribute(ElementNode element, in RenderTreeFrame attribute, PatchWriter writer)
    {
        var name = attribute.AttributeName;
        if (attribute.AttributeEventHandlerId != 0)
        {
            element.Events[name] = attribute.AttributeEventHandlerId;
            _eventElements[attribute.AttributeEventHandlerId] = element;
            writer.SetEvent(element.Id, ToEventName(name), attribute.AttributeEventHandlerId);
            return;
        }

        if (element.Events.Remove(name))
        {
            writer.RemoveEvent(element.Id, ToEventName(name));
        }

        var value = ToProtocolValue(attribute.AttributeValue);
        element.Attributes[name] = value;
        writer.SetAttribute(element.Id, name, value);
    }

    private static void RemoveAttribute(ElementNode element, string name, PatchWriter writer)
    {
        if (element.Events.Remove(name))
        {
            writer.RemoveEvent(element.Id, ToEventName(name));
            return;
        }

        element.Attributes.Remove(name);
        writer.RemoveAttribute(element.Id, name);
    }

    private static string ToEventName(string attributeName)
    {
        return attributeName.StartsWith(EventAttributePrefix, StringComparison.Ordinal)
            ? attributeName[EventAttributePrefix.Length..]
            : attributeName;
    }

    // Blazor turns element attribute values into strings, except a true boolean. Controls format numbers and
    // booleans culture-invariant themselves before handing them over.
    private static string? ToProtocolValue(object? value)
    {
        return value switch
        {
            null => null,
            string text => text,
            bool boolean => boolean ? "true" : "false",
            _ => value.ToString(),
        };
    }

    // Where a container's child lands in the host: in the element itself, or for a component, in the nearest
    // element around it, after the host nodes of everything before the component.
    private static (ElementNode Host, int Index) HostPosition(Container container, int childIndex)
    {
        var index = container.HostIndexAt(childIndex);
        while (container is ComponentNode)
        {
            var parent = container.Parent ?? throw new InvalidOperationException("A component isn't in the tree.");
            index += parent.HostIndexOf(container);
            container = parent;
        }

        return ((ElementNode)container, index);
    }

    private static IEnumerable<uint> HostNodeIds(Node node)
    {
        switch (node)
        {
            case ElementNode element:
                yield return element.Id;
                break;
            case TextNode text when text.IsInHost:
                yield return text.Id;
                break;
            case ComponentNode component:
                foreach (var child in component.Children)
                {
                    foreach (var id in HostNodeIds(child))
                    {
                        yield return id;
                    }
                }

                break;
        }
    }

    private static ElementNode ElementAt(Container parent, int childIndex)
    {
        return parent.Children[childIndex] as ElementNode
            ?? throw new InvalidOperationException($"Child {childIndex} of a render diff isn't an element.");
    }

    // Among the nodes the host has in the same element, as the hosts see them: a component's nodes sit directly in the
    // element around it, so a page wrapped in a component still has the other pages as siblings.
    private static bool HasLaterHostSibling(ElementNode element, IReadOnlyCollection<string> elementTypes)
    {
        var host = HostElement(element.Parent);
        if (host is null)
        {
            return false;
        }

        var isAfterElement = false;
        foreach (var node in HostChildren(host))
        {
            if (ReferenceEquals(node, element))
            {
                isAfterElement = true;
            }
            else if (isAfterElement && node is ElementNode sibling && elementTypes.Contains(sibling.Type))
            {
                return true;
            }
        }

        return false;
    }

    // The container itself, or for a component, the nearest element around it. Null when that component was removed.
    private static ElementNode? HostElement(Container? container)
    {
        while (container is ComponentNode)
        {
            container = container.Parent;
        }

        return container as ElementNode;
    }

    private static IEnumerable<Node> HostChildren(Container container)
    {
        foreach (var child in container.Children)
        {
            if (child is ComponentNode component)
            {
                foreach (var node in HostChildren(component))
                {
                    yield return node;
                }
            }
            else if (child.HostNodeCount > 0)
            {
                yield return child;
            }
        }
    }

    private static TextNode TextAt(Container parent, int childIndex)
    {
        return parent.Children[childIndex] as TextNode
            ?? throw new InvalidOperationException($"Child {childIndex} of a render diff isn't text.");
    }

    private abstract class Node
    {
        public Container? Parent { get; set; }

        // The place in the parent, and the number of host nodes before it there. Only its Container knows whether they are up to date.
        public int Index { get; set; }

        public int HostIndex { get; set; }

        public virtual int HostNodeCount => 1;
    }

    // Counting the siblings before a child for each edit takes time that grows with the square of the rows in a list. So the children
    // remember their places. Blazor's edits go from the first child to the last, so only the ones after the last edit are counted.
    private abstract class Container : Node
    {
        private readonly List<Node> _children = [];
        // So many of the first ones know their places.
        private int _placed;

        public IReadOnlyList<Node> Children => _children;

        public void Insert(int index, Node child)
        {
            _children.Insert(index, child);
            child.Parent = this;
            _placed = Math.Min(_placed, index);
            OnHostNodesAdded(child.HostNodeCount);
        }

        public void RemoveAt(int index)
        {
            var child = _children[index];
            _children.RemoveAt(index);
            child.Parent = null;
            _placed = Math.Min(_placed, index);
            OnHostNodesAdded(-child.HostNodeCount);
        }

        public void Permute(IReadOnlyList<(int From, int To)> permutation)
        {
            var original = _children.ToArray();
            foreach (var (from, to) in permutation)
            {
                _children[to] = original[from];
            }

            _placed = 0;
        }

        // The number of host nodes in the children before that index.
        public int HostIndexAt(int index)
        {
            while (_placed < index)
            {
                PlaceNext();
            }

            return index == 0 ? 0 : _children[index - 1].HostIndex + _children[index - 1].HostNodeCount;
        }

        public int HostIndexOf(Node child)
        {
            while (!IsPlaced(child))
            {
                PlaceNext();
            }

            return child.HostIndex;
        }

        // Less than none: they were removed.
        protected virtual void OnHostNodesAdded(int count)
        {
        }

        public void OnHostNodesAddedTo(Node child, int count)
        {
            if (IsPlaced(child))
            {
                _placed = child.Index + 1;
            }

            OnHostNodesAdded(count);
        }

        private bool IsPlaced(Node child) => child.Index < _placed && ReferenceEquals(_children[child.Index], child);

        private void PlaceNext()
        {
            var child = _children[_placed];
            child.Index = _placed;
            child.HostIndex = HostIndexAt(_placed);
            _placed++;
        }
    }

    private sealed class ElementNode(uint id, string type) : Container
    {
        public uint Id { get; } = id;

        public string Type { get; } = type;

        public Dictionary<string, string?> Attributes { get; } = [];

        // The handler ids by the attribute's name, such as "onclick".
        public Dictionary<string, ulong> Events { get; } = [];
    }

    // Not in the host itself: its children are in the element around it.
    private sealed class ComponentNode : Container
    {
        private int _hostNodeCount;

        public override int HostNodeCount => _hostNodeCount;

        protected override void OnHostNodesAdded(int count)
        {
            _hostNodeCount += count;
            Parent?.OnHostNodesAddedTo(this, count);
        }
    }

    private sealed class TextNode(uint id, string text) : Node
    {
        public uint Id { get; } = id;

        public string Text { get; set; } = text;

        public bool IsInHost { get; set; }

        public override int HostNodeCount => IsInHost ? 1 : 0;
    }

    // Counts in a few steps how many positions before one are in the set (a Fenwick tree).
    private sealed class PositionSet(int size)
    {
        private readonly int[] _counts = new int[size + 1];

        public void Add(int position)
        {
            for (var index = position + 1; index < _counts.Length; index += index & -index)
            {
                _counts[index]++;
            }
        }

        public int CountBefore(int position)
        {
            var count = 0;
            for (var index = position; index > 0; index -= index & -index)
            {
                count += _counts[index];
            }

            return count;
        }
    }
}
