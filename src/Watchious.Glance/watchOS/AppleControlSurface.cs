using System.Runtime.InteropServices;

namespace Watchious.Glance;

// The Control Center, whose toggles the widget extension draws. A tap on one comes through the SwiftUI host (watchOS/Controls.swift).
internal sealed partial class AppleControlSurface : IControlSurface
{
    // Static, as the native callback is.
    private static Func<string, bool, Task>? _set;
    private readonly AppleGlanceSurface _files = new("controls");

    public string? Read(string id)
    {
        return _files.Read(id);
    }

    public void Show(string id, string data)
    {
        _files.Show(id, data);
    }

    public unsafe void Listen(Func<string, bool, Task> set)
    {
        _set = set;
        ListenToTaps(&OnTap);
    }

    [UnmanagedCallersOnly]
    private static unsafe void OnTap(long token, byte* id, int isOn)
    {
        _ = SetAsync(token, Marshal.PtrToStringUTF8((nint)id) ?? "", isOn != 0);
    }

    // The watch may suspend the app after it.
    private static async Task SetAsync(long token, string id, bool isOn)
    {
        await _set!(id, isOn);
        WorkDone(token);
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_controls_listen")]
    private static unsafe partial void ListenToTaps(delegate* unmanaged<long, byte*, int, void> onTap);

    [LibraryImport("__Internal", EntryPoint = "watchious_work_done")]
    private static partial void WorkDone(long token);
}
