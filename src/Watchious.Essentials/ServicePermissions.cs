namespace Watchious.Essentials;

internal static class ServicePermissions
{
    // For a service that asks on its first use, and works with less than all (Limited).
    public static async Task EnsureAllowedAsync<TPermission>(this IPermissions permissions, string refusal)
        where TPermission : Permissions.BasePermission, new()
    {
        var status = await permissions.CheckStatusAsync<TPermission>();
        if (status is PermissionStatus.Unknown or PermissionStatus.Denied)
        {
            status = await permissions.RequestAsync<TPermission>();
        }

        if (status == PermissionStatus.Disabled)
        {
            throw new FeatureNotEnabledException("The location is turned off in the watch's settings.");
        }

        if (status is not (PermissionStatus.Granted or PermissionStatus.Limited))
        {
            throw new PermissionException(refusal);
        }
    }
}
