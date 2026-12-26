namespace Watchious.Protocol;

/// <summary>What a patch changes in the host's tree of controls.</summary>
/// <remarks>
/// Protocol v3: after each render batch the renderer sends the native host one buffer of patches, little-endian: int32 version
/// (PatchProtocol.Version), then operations until the end of the buffer, each a byte PatchOperation followed by its fields:
/// <code>
/// CreateElement    u32 id, string type
/// CreateText       u32 id, string text
/// SetAttribute     u32 id, string name, string? value
/// RemoveAttribute  u32 id, string name
/// SetEvent         u32 id, string event, u64 eventHandlerId   (replaces the event's previous handler)
/// RemoveEvent      u32 id, string event
/// SetText          u32 id, string text
/// InsertChild      u32 parentId, i32 index, u32 childId
/// RemoveChild      u32 parentId, i32 index                    (the host forgets the child and its subtree)
/// MoveChild        u32 parentId, i32 fromIndex, i32 toIndex   (toIndex counts after the removal)
/// Reset            u32 0                                      (the host forgets every node but the root)
/// </code>
/// <para>A string is an int32 UTF-8 byte length (-1 for null) and the bytes.</para>
/// <para>A host that can't apply a batch says so, and refuses the batches after it until one starts with a Reset, which only
/// the first operation of a batch can be: its tree misses changes that later batches build on. The renderer then sends the
/// whole tree again, with the node ids and event handler ids it had. A renderer's first batch starts with a Reset too.</para>
/// <para>Node ids are never reused for another node. Node 0 is the root, which the host owns from the start. Only elements and
/// text reach the host: Blazor components are transparent, so a component's nodes sit directly in the element that contains the
/// component. A created node is detached until an InsertChild places it. A host joins the text inside a Label; blank text comes
/// only there, not the whitespace between controls in the Razor markup (WatchiousRenderer.TextElementTypes).</para>
/// </remarks>
public enum PatchOperation : byte
{
    /// <summary>A new control, which isn't on the screen yet.</summary>
    CreateElement = 1,

    /// <summary>A new text, which isn't on the screen yet.</summary>
    CreateText = 2,

    /// <summary>A control's attribute has a new value.</summary>
    SetAttribute = 3,

    /// <summary>A control has lost an attribute.</summary>
    RemoveAttribute = 4,

    /// <summary>A control raises an event from now on, or with another handler.</summary>
    SetEvent = 5,

    /// <summary>A control doesn't raise an event any more.</summary>
    RemoveEvent = 6,

    /// <summary>A text has changed.</summary>
    SetText = 7,

    /// <summary>A node has a place in another one now.</summary>
    InsertChild = 8,

    /// <summary>A node is gone, with all that is in it.</summary>
    RemoveChild = 9,

    /// <summary>A node has another place in the same parent.</summary>
    MoveChild = 10,

    /// <summary>Everything starts again: only the root is left.</summary>
    Reset = 11,
}

/// <summary>What the renderer and the hosts agree on, besides the operations.</summary>
public static class PatchProtocol
{
    /// <summary>The protocol's version, at the start of each buffer.</summary>
    public const int Version = 3;

    /// <summary>The id of the root, which the host owns from the start.</summary>
    public const uint RootNodeId = 0;
}
