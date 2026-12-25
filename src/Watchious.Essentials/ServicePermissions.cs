namespace Watchious.Essentials;

internal static class ServicePermissions
{
    // For a service that asks on its first use, and works with less than all (Limited). False when the feature is off in the
    // watch's settings.
    public static async Task<bool> EnsureAllowedAsync<TPermission>(this IPermissions permissions, string refusal)
        where TPermission : Permissions.BasePermission, new()
    {
        var status = await permissions.CheckStatusAsync<TPermission>();
        if (status is PermissionStatus.Unknown or PermissionStatus.Denied)
        {
            status = await permissions.RequestAsync<TPermission>();
        }

        return status switch
        {
            PermissionStatus.Granted or PermissionStatus.Limited => true,
            PermissionStatus.Disabled => false,
            _ => throw new PermissionException(refusal),
        };
    }
}
