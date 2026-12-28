using Watchious.Essentials;

namespace Watchious.Core.Tests;

internal sealed class FakePermissions : IPermissions
{
    public List<Type> Asked { get; } = [];

    public Dictionary<Type, PermissionStatus> Answers { get; } = [];

    public TaskCompletionSource<PermissionStatus>? Question { get; set; }

    public Task<PermissionStatus> CheckStatusAsync<TPermission>()
        where TPermission : Permissions.BasePermission, new()
    {
        return Task.FromResult(PermissionStatus.Unknown);
    }

    public Task<PermissionStatus> RequestAsync<TPermission>()
        where TPermission : Permissions.BasePermission, new()
    {
        Asked.Add(typeof(TPermission));
        return Question?.Task ?? Task.FromResult(Answers.GetValueOrDefault(typeof(TPermission), PermissionStatus.Granted));
    }

    public bool ShouldShowRationale<TPermission>()
        where TPermission : Permissions.BasePermission, new()
    {
        return false;
    }
}
