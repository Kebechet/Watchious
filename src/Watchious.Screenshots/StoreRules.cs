namespace Watchious.Screenshots;

/// <summary>The sizes of a watch's picture that the stores take.</summary>
public static class StoreRules
{
    private const int SmallestForGooglePlay = 384;

    // https://developer.apple.com/help/app-store-connect/reference/app-information/screenshot-specifications/
    private static readonly (int Width, int Height)[] AppStoreSizes = [(422, 514), (410, 502), (416, 496), (396, 484), (368, 448), (312, 390)];

    /// <summary>The simulators whose screens have one of these sizes, the largest first. The 40, 41 and 42 mm watches have none.</summary>
    public static IReadOnlyList<string> AppStoreWatchSizes { get; } = ["(49mm)", "(46mm)", "(45mm)", "(44mm)"];

    /// <summary>Null when the store takes the picture as it is.</summary>
    public static string? FindProblem(bool isWearOS, int width, int height)
    {
        if (isWearOS)
        {
            // https://support.google.com/googleplay/android-developer/answer/9866151
            return width == height && width >= SmallestForGooglePlay
                ? null
                : $"Google Play takes only square pictures of a watch, of {SmallestForGooglePlay}x{SmallestForGooglePlay} pixels or more, and these are {width}x{height}. Take them on a round watch, such as Android Studio's \"Wear OS Large Round\" emulator.";
        }

        return AppStoreSizes.Contains((width, height))
            ? null
            : $"App Store Connect takes no pictures of {width}x{height}. Take them in a 44, 46 or 49 mm simulator, such as -p:Device=\"Apple Watch Ultra 4 (49mm)\".";
    }
}
