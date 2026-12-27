using System.Runtime.InteropServices;

namespace Watchious.Glance;

// The widget extension that the build makes from extension/watchOS/ draws them, in a process of its own.
internal sealed partial class AppleGlanceSurface(string kind) : IGlanceSurface
{
    private readonly string _kind = kind;
    private readonly GlanceFiles _files = new(Path.Combine(FindFolder(), kind));

    public string? Read(string id)
    {
        return _files.Read(id);
    }

    public void Show(string id, string data)
    {
        _files.Write(id, data);
        ReloadWidget($"{_kind}.{id}");
    }

    private static string FindFolder()
    {
        var group = AppContext.GetData("Watchious.AppGroup") as string ?? throw new InvalidOperationException("The app was built without the targets of Kebechet.Watchious.Glance.");
        var container = FindGroupContainer(group)
            ?? throw new InvalidOperationException($"The app isn't signed for its App Group {group}, through which its complications and cards get their data.");
        return Path.Combine(container, "Library", "Application Support", "watchious");
    }

    // Null when the app's entitlements don't have the group.
    [LibraryImport("__Internal", EntryPoint = "watchious_glance_group_container", StringMarshalling = StringMarshalling.Utf8)]
    private static partial string? FindGroupContainer(string group);

    [LibraryImport("__Internal", EntryPoint = "watchious_glance_reload", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void ReloadWidget(string kind);
}
