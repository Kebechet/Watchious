using System.Runtime.InteropServices;

namespace Watchious.Samples.Counter;

/// <summary>The count on the Apple Watch's face and in its Smart Stack. The app's project has its Swift files, in Platforms/watchOS.</summary>
internal static partial class CounterWidget
{
    public static void Show(int count)
    {
        // The watch app is built as one for an iPhone. In the preview and on Wear OS there is no Swift.
        if (OperatingSystem.IsIOS())
        {
            ShowCount(count);
        }
    }

    [LibraryImport("__Internal", EntryPoint = "counter_widget_show")]
    private static partial void ShowCount(int count);
}
