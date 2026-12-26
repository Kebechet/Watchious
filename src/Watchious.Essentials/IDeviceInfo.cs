namespace Watchious.Essentials;

/// <summary>MAUI Essentials' IDeviceInfo: which watch the app runs on.</summary>
public interface IDeviceInfo
{
    /// <summary>Wear OS or watchOS.</summary>
    WatchPlatform Platform { get; }

    /// <summary>Who made the watch, such as "Apple" or "samsung".</summary>
    string Manufacturer { get; }

    /// <summary>The hardware model, for example "Watch7,1" or "SM-L310".</summary>
    string Model { get; }

    /// <summary>
    /// What the user calls a Wear OS watch, such as "Anna's Watch". An Apple Watch gives an app only the kind of watch, "Apple
    /// Watch".
    /// </summary>
    string Name { get; }

    /// <summary>The kind of device. Always Watch.</summary>
    DeviceIdiom Idiom { get; }

    /// <summary>Whether it is a real watch.</summary>
    DeviceType DeviceType { get; }

    /// <summary>The version of watchOS, or of Android on Wear OS.</summary>
    Version OSVersion { get; }

    /// <summary>Whether the screen is round. Never on an Apple Watch.</summary>
    bool IsRoundScreen { get; }

    /// <summary>
    /// The arm the user wears the watch on, as set up on an Apple Watch. Null on Wear OS, which doesn't tell.
    /// </summary>
    WatchSide? WristSide { get; }

    /// <summary>
    /// The side of the watch that its Digital Crown is on, as set up on an Apple Watch. Null on Wear OS, which doesn't tell.
    /// </summary>
    WatchSide? CrownSide { get; }
}

/// <summary>The watch's system. The platform names keep their brands' casing, like MAUI's DevicePlatform.watchOS.</summary>
public enum WatchPlatform
{
    /// <summary>Google's Wear OS.</summary>
    WearOS,

    /// <summary>Apple's watchOS.</summary>
    watchOS,
}

/// <summary>What kind of device the app runs on, under MAUI's name.</summary>
public enum DeviceIdiom
{
    /// <summary>A watch.</summary>
    Watch,
}

/// <summary>Whether the app runs on a real device.</summary>
public enum DeviceType
{
    /// <summary>Nobody can tell.</summary>
    Unknown,

    /// <summary>A real watch.</summary>
    Physical,

    /// <summary>An emulator, a simulator or the preview.</summary>
    Virtual,
}

/// <summary>The left or the right, for the wrist and the Digital Crown.</summary>
public enum WatchSide
{
    /// <summary>On the left.</summary>
    Left,

    /// <summary>On the right.</summary>
    Right,
}
