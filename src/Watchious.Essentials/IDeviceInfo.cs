namespace Watchious.Essentials;

public interface IDeviceInfo
{
    WatchPlatform Platform { get; }

    string Manufacturer { get; }

    // The hardware model, for example "Watch7,1" or "SM-L310".
    string Model { get; }

    // What the user calls a Wear OS watch, such as "Anna's Watch". An Apple Watch gives an app only the kind of watch, "Apple Watch".
    string Name { get; }

    // Always Watch.
    DeviceIdiom Idiom { get; }

    DeviceType DeviceType { get; }

    Version OSVersion { get; }

    bool IsRoundScreen { get; }

    // The arm the user wears the watch on and the side of its Digital Crown, as set up on an Apple Watch. Null on Wear OS, which
    // doesn't tell.
    WatchSide? WristSide { get; }

    WatchSide? CrownSide { get; }
}

// The platform names keep their brands' casing, like MAUI's DevicePlatform.watchOS.
public enum WatchPlatform
{
    WearOS,
    watchOS,
}

public enum DeviceIdiom
{
    Watch,
}

public enum DeviceType
{
    Unknown,
    Physical,

    // An emulator, a simulator or the preview.
    Virtual,
}

public enum WatchSide
{
    Left,
    Right,
}
