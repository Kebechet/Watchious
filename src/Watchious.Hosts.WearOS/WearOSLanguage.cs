using System.Globalization;
using Android.Content;
using Android.Content.Res;
using Android.OS;
using Watchious.Hosting;

namespace Watchious.Hosts.WearOS;

// The language .NET shows the app in. Android tells a running app when the user picks another one, and .NET reads it only once.
internal sealed class WearOSLanguage(Action onChanged) : Java.Lang.Object, IComponentCallbacks
{
    // The user's languages, the most preferred one first.
    public static string Current { get; private set; } = "";

    public static void Start(Context context, Action onChanged)
    {
        Refresh();
        context.RegisterComponentCallbacks(new WearOSLanguage(onChanged));
    }

    public void OnConfigurationChanged(Configuration newConfig)
    {
        if (Refresh())
        {
            onChanged();
        }
    }

    public void OnLowMemory()
    {
    }

    private static bool Refresh()
    {
        var current = LocaleList.Default.ToLanguageTags() ?? "";
        if (current == Current)
        {
            return false;
        }

        Current = current;
        CultureInfo.CurrentCulture.ClearCachedData();
        AppLanguages.Use(AppLanguages.Read(current));
        return true;
    }
}
