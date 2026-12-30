using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Enums.Errors;
using Kebechet.Types.Health.Models;

namespace Watchious.Health;

// What IHealthService says about permissions, by Kebechet.Maui.Health's rules: one status per read and per write.
internal sealed class HealthPermissions(IHealthBackend backend)
{
    public async Task<RequestPermissionResult> RequestAsync(
        IList<HealthPermissionDto> permissions,
        bool canRequestBackgroundRead,
        CancellationToken cancellationToken)
    {
        // Both before IsSupported, so that the desktop preview finds a mistake too.
        var unsupported = permissions.Select(permission => permission.HealthDataType).Except(backend.SupportedDataTypes).ToList();
        if (unsupported.Count > 0)
        {
            throw new HealthDataTypeNotSupportedException(unsupported, backend.PlatformName, backend.SupportedDataTypes);
        }

        if (canRequestBackgroundRead)
        {
            backend.EnsureBackgroundReadDeclared();
        }

        if (!backend.IsSupported)
        {
            return new RequestPermissionResult { Error = RequestPermissionError.SdkUnavailable };
        }

        var requested = permissions.SelectMany(ToRequested).Distinct().ToList();
        try
        {
            var answer = await backend.RequestPermissionsAsync([.. requested.Where(IsOffered)], canRequestBackgroundRead, cancellationToken);
            var statuses = GetStatuses(requested);
            var denied = statuses
                .Where(status => status.Status is not (HealthPermissionStatus.Granted or HealthPermissionStatus.Undisclosed))
                .Select(status => status.Permission)
                .ToList();
            return new RequestPermissionResult
            {
                Error = denied.Count > 0 ? RequestPermissionError.MissingPermissions : null,
                PermissionStatuses = statuses,
                DeniedPermissions = denied,
                BackgroundReadStatus = answer.BackgroundReadStatus,
                IsPermissionScreenShown = answer.IsScreenShown,
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new RequestPermissionResult { Error = RequestPermissionError.Cancelled };
        }
        catch (Exception exception)
        {
            return new RequestPermissionResult { Error = RequestPermissionError.ProblemWhileGrantingPermissions, ErrorException = exception };
        }
    }

    public IList<HealthPermissionStatusResult> GetStatuses(IEnumerable<HealthPermissionDto> permissions)
    {
        return
        [
            .. permissions.SelectMany(permission => permission.ToSingleAccessPermissions()).Select(permission => new HealthPermissionStatusResult
            {
                Permission = permission,
                Status = backend.IsSupported && IsOffered(permission) ? backend.GetPermissionStatus(permission) : HealthPermissionStatus.Unavailable,
            }),
        ];
    }

    // A workout is always saved, so ExerciseSession asks for that whatever its PermissionType is.
    private static IEnumerable<HealthPermissionDto> ToRequested(HealthPermissionDto permission)
    {
        var requested = permission.ToSingleAccessPermissions();
        return permission.HealthDataType == HealthDataType.ExerciseSession
            ? requested.Append(permission with { PermissionType = PermissionType.Write })
            : requested;
    }

    private bool IsOffered(HealthPermissionDto permission)
    {
        var isOffered = permission.PermissionType == PermissionType.Read
            ? HealthDataTypes.IsReadable(permission.HealthDataType)
            : HealthDataTypes.IsWritable(permission.HealthDataType);
        return isOffered && backend.SupportedDataTypes.Contains(permission.HealthDataType);
    }
}
