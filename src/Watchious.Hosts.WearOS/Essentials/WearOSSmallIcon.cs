using Android.Content;

namespace Watchious.Hosts.WearOS.Essentials;

// The icon of the app's notifications and ongoing activities. Wear OS draws it in one color, so only its shape shows.
internal static class WearOSSmallIcon
{
    // Kebechet.Watchious.Sdk's image tool draws it from the app's WatchiousAppIcon or WatchiousNotificationIcon.
    private const string ShapeName = "watchious_notification_icon";

    public static int Get(Context context)
    {
        var shape = context.Resources!.GetIdentifier(ShapeName, "drawable", context.PackageName);
        if (shape != 0)
        {
            return shape;
        }

        // Android refuses a notification without an icon; an app without one of its own gets a system icon.
        return context.ApplicationInfo!.Icon != 0 ? context.ApplicationInfo.Icon : Android.Resource.Drawable.IcDialogInfo;
    }
}
