namespace Watchious.Glance;

/// <summary>What the watch does with the app's watch face.</summary>
public enum WatchFaceState
{
    /// <summary>The watch takes no faces from apps: an Apple Watch, and one with an earlier Wear OS than 6.</summary>
    NotSupported,

    /// <summary>The watch doesn't have it: the user removed it, or the app got its face with an update.</summary>
    NotInstalled,

    /// <summary>It is among the watch's faces, and the user has another one.</summary>
    Installed,

    /// <summary>The user has it on the watch.</summary>
    Active,
}
