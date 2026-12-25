namespace Watchious.Essentials;

// The permissions that IPermissions asks for, by MAUI Essentials' names. Each needs its declaration in the app's project, a
// <WatchiousUsageDescription Include="..." Text="Why the app needs it." />, except PostNotifications.
public static class Permissions
{
    public abstract class BasePermission
    {
        private protected BasePermission()
        {
        }
    }

    // Declared as Location: where the watch is while the user uses the app (IGeolocation).
    public sealed class LocationWhenInUse : BasePermission;

    // Declared as Location and LocationAlways: also while the app isn't on the screen. The user is asked for LocationWhenInUse
    // first, and then for this.
    public sealed class LocationAlways : BasePermission;

    // Notifications (ILocalNotifications, IPushNotifications). It needs no declaration.
    public sealed class PostNotifications : BasePermission;

    // Declared as Microphone. Watchious records no sound itself; the permission is for the app's own native code.
    public sealed class Microphone : BasePermission;

    // Declared as Bluetooth: connecting to devices nearby, such as a heart rate strap, from the app's own native code. Before
    // Android 12 it is granted with the installation.
    public sealed class Bluetooth : BasePermission;

    // Declared as Motion: the user's steps (IPedometer). Motion & Fitness on watchOS, physical activity on Wear OS. MAUI has none
    // on Android, where its Sensors stands for the body sensors.
    public sealed class Motion : BasePermission;

    // For what has no type here: an app derives its own class with Android's names, such as "android.permission.CAMERA", which
    // its AndroidManifest.xml declares. An Apple Watch knows none of them, and reports Granted.
    public abstract class AndroidPermission : BasePermission
    {
        public abstract IReadOnlyCollection<string> RequiredPermissions { get; }
    }
}
