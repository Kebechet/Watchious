namespace Watchious.Protocol;

// Protocol v3: after each render batch the renderer sends the native host one buffer of patches, little-endian:
//
//   int32 version (PatchProtocol.Version), then operations until the end of the buffer, each a byte
//   PatchOperation followed by its fields:
//
//   CreateElement    u32 id, string type
//   CreateText       u32 id, string text
//   SetAttribute     u32 id, string name, string? value
//   RemoveAttribute  u32 id, string name
//   SetEvent         u32 id, string event, u64 eventHandlerId   (replaces the event's previous handler)
//   RemoveEvent      u32 id, string event
//   SetText          u32 id, string text
//   InsertChild      u32 parentId, i32 index, u32 childId
//   RemoveChild      u32 parentId, i32 index                    (the host forgets the child and its subtree)
//   MoveChild        u32 parentId, i32 fromIndex, i32 toIndex   (toIndex counts after the removal)
//   Reset            u32 0                                      (the host forgets every node but the root)
//
//   A string is an int32 UTF-8 byte length (-1 for null) and the bytes.
//
// A host that can't apply a batch says so, and refuses the batches after it until one starts with a Reset, which only
// the first operation of a batch can be: its tree misses changes that later batches build on. The renderer then sends
// the whole tree again, with the node ids and event handler ids it had. A renderer's first batch starts with a Reset too.
//
// Node ids are never reused for another node. Node 0 is the root, which the host owns from the start. Only elements and text
// reach the host: Blazor components are transparent, so a component's nodes sit directly in the element that
// contains the component. A created node is detached until an InsertChild places it. Text arrives as it is in
// the Razor markup, including the whitespace between controls: a host joins the text inside a Label and
// skips blank text in layouts, as a browser collapses whitespace between blocks.
public enum PatchOperation : byte
{
    CreateElement = 1,
    CreateText = 2,
    SetAttribute = 3,
    RemoveAttribute = 4,
    SetEvent = 5,
    RemoveEvent = 6,
    SetText = 7,
    InsertChild = 8,
    RemoveChild = 9,
    MoveChild = 10,
    Reset = 11,
}

public static class PatchProtocol
{
    public const int Version = 3;

    public const uint RootNodeId = 0;
}
