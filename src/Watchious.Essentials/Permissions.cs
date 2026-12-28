namespace Watchious.Essentials;

/// <summary>The permissions that IPermissions asks for, by MAUI Essentials' names.</summary>
/// <remarks>
/// Each needs its declaration in the app's project, except PostNotifications:
/// <code>
/// &lt;WatchiousUsageDescription Include="..." Text="Why the app needs it." /&gt;
/// </code>
/// </remarks>
public static class Permissions
{
    /// <summary>What all permissions derive from.</summary>
    public abstract class BasePermission
    {
        private protected BasePermission()
        {
        }
    }

    /// <summary>Where the watch is while the user uses the app (IGeolocation). Declared as Location.</summary>
    public sealed class LocationWhenInUse : BasePermission;

    /// <summary>Where the watch is also while the app isn't on the screen. Declared as Location and LocationAlways.</summary>
    /// <remarks>The user is asked for LocationWhenInUse first, and then for this.</remarks>
    public sealed class LocationAlways : BasePermission;

    /// <summary>Notifications (ILocalNotifications, IPushNotifications). It needs no declaration.</summary>
    public sealed class PostNotifications : BasePermission;

    /// <summary>The microphone. Declared as Microphone.</summary>
    /// <remarks>Watchious records no sound itself; the permission is for the app's own native code.</remarks>
    public sealed class Microphone : BasePermission;

    /// <summary>
    /// Connecting to devices nearby, such as a heart rate strap (IBluetooth of Kebechet.Watchious.Bluetooth). Declared as Bluetooth.
    /// </summary>
    /// <remarks>Before Android 12 it is granted with the installation.</remarks>
    public sealed class Bluetooth : BasePermission;

    /// <summary>The user's steps (IPedometer). Declared as Motion.</summary>
    /// <remarks>
    /// Motion &amp; Fitness on watchOS, physical activity on Wear OS. MAUI has none on Android, where its Sensors stands for
    /// the body sensors.
    /// </remarks>
    public sealed class Motion : BasePermission;

    /// <summary>A permission of Android's that has no type here.</summary>
    /// <remarks>
    /// An app derives its own class with Android's names, such as "android.permission.CAMERA", which its AndroidManifest.xml
    /// declares. An Apple Watch knows none of them, and reports Granted.
    /// </remarks>
    public abstract class AndroidPermission : BasePermission
    {
        /// <summary>Android's names of what the app asks for.</summary>
        public abstract IReadOnlyCollection<string> RequiredPermissions { get; }
    }
}
