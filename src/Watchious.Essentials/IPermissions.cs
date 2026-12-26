namespace Watchious.Essentials;

/// <summary>MAUI Essentials' permissions: what the user allows the app.</summary>
/// <remarks>
/// The types are in Permissions:
/// <code>
/// var status = await Permissions.CheckStatusAsync&lt;Permissions.LocationWhenInUse&gt;();
/// </code>
/// The services ask by themselves on their first use (IGeolocation, IPedometer, ILocalNotifications). With this an app asks at
/// a better time, explains why, and helps a user who said no. Both methods throw PermissionException when the app's project
/// doesn't declare what it asks for, and the message says what to add.
/// </remarks>
public interface IPermissions
{
    /// <summary>Whether the user allows something. Never asks the user.</summary>
    /// <typeparam name="TPermission">One of Permissions, such as Permissions.LocationWhenInUse.</typeparam>
    /// <returns>What the user allows.</returns>
    /// <exception cref="PermissionException">The app's project doesn't declare the permission.</exception>
    Task<PermissionStatus> CheckStatusAsync<TPermission>()
        where TPermission : Permissions.BasePermission, new();

    /// <summary>Asks the user, if the watch still lets the app ask.</summary>
    /// <remarks>
    /// watchOS asks once. Wear OS stops asking after the second refusal. After that only the watch's settings help
    /// (IAppInfo.ShowSettingsUI). Needs the app on the screen.
    /// </remarks>
    /// <typeparam name="TPermission">One of Permissions, such as Permissions.LocationWhenInUse.</typeparam>
    /// <returns>What the user allows then.</returns>
    /// <exception cref="PermissionException">The app's project doesn't declare the permission.</exception>
    Task<PermissionStatus> RequestAsync<TPermission>()
        where TPermission : Permissions.BasePermission, new();

    /// <summary>
    /// Whether the user has refused and the watch would ask once more, so a word about why it is needed helps now. Always false
    /// on watchOS, which doesn't ask twice.
    /// </summary>
    /// <typeparam name="TPermission">One of Permissions, such as Permissions.LocationWhenInUse.</typeparam>
    /// <returns>True when the app should explain itself before it asks.</returns>
    bool ShouldShowRationale<TPermission>()
        where TPermission : Permissions.BasePermission, new();
}

/// <summary>What the user allows.</summary>
public enum PermissionStatus
{
    /// <summary>The app hasn't asked yet, or the user closed the question without an answer.</summary>
    Unknown = 0,

    /// <summary>The user said no.</summary>
    Denied = 1,

    /// <summary>The feature itself is off in the watch's settings, as location can be. The app can't ask then.</summary>
    Disabled = 2,

    /// <summary>The user said yes.</summary>
    Granted = 3,

    /// <summary>watchOS only: the user can't allow it, for example because of Screen Time's limits.</summary>
    Restricted = 4,

    /// <summary>
    /// Allowed with less than the app asked for: only the approximate location, or on watchOS notifications that come quietly.
    /// </summary>
    Limited = 5,
}
