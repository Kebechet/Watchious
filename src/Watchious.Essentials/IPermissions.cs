namespace Watchious.Essentials;

// MAUI Essentials' permissions: what the user allows the app. The types are in Permissions:
//
//     var status = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
//
// The services ask by themselves on their first use (IGeolocation, IPedometer, ILocalNotifications). With this an app asks at a
// better time, explains why, and helps a user who said no. Both methods throw PermissionException when the app's project
// doesn't declare what it asks for, and the message says what to add.
public interface IPermissions
{
    // Never asks the user.
    Task<PermissionStatus> CheckStatusAsync<TPermission>()
        where TPermission : Permissions.BasePermission, new();

    // Asks the user, if the watch still lets the app ask, and returns what holds then. watchOS asks once. Wear OS stops asking
    // after the second refusal. After that only the watch's settings help (IAppInfo.ShowSettingsUI). Needs the app on the screen.
    Task<PermissionStatus> RequestAsync<TPermission>()
        where TPermission : Permissions.BasePermission, new();

    // Whether the user has refused and the watch would ask once more, so a word about why it is needed helps now. Always false
    // on watchOS, which doesn't ask twice.
    bool ShouldShowRationale<TPermission>()
        where TPermission : Permissions.BasePermission, new();
}

public enum PermissionStatus
{
    // The app hasn't asked yet, or the user closed the question without an answer.
    Unknown = 0,

    Denied = 1,

    // The feature itself is off in the watch's settings, as location can be. The app can't ask then.
    Disabled = 2,

    Granted = 3,

    // watchOS only: the user can't allow it, for example because of Screen Time's limits.
    Restricted = 4,

    // Allowed with less than the app asked for: only the approximate location, or on watchOS notifications that come quietly.
    Limited = 5,
}
