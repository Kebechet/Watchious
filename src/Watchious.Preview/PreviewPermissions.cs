using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Preview;

// Answers for the user, with what is picked on the page. Nothing is asked before when the page is loaded, so that a page of the
// app that explains and asks shows each step. What the page picks later holds for what the app has asked too, as a change in
// the watch's settings does.
internal sealed class PreviewPermissions(PreviewWatch watch, ILoggerFactory loggers) : IPermissions
{
    // By the permission's name: how often the user was asked.
    private readonly ConcurrentDictionary<string, int> _questions = new();

    private PermissionStatus Answer => watch.Settings.PermissionAnswer;

    public Task<PermissionStatus> CheckStatusAsync<TPermission>()
        where TPermission : Permissions.BasePermission, new()
    {
        return Task.FromResult(GetStatus(typeof(TPermission).Name));
    }

    public Task<PermissionStatus> RequestAsync<TPermission>()
        where TPermission : Permissions.BasePermission, new()
    {
        var permission = typeof(TPermission).Name;
        if (GetStatus(permission) is PermissionStatus.Unknown or PermissionStatus.Denied)
        {
            CountQuestion(permission);
        }

        var status = GetStatus(permission);
        Log(permission, status);
        return Task.FromResult(status);
    }

    public bool ShouldShowRationale<TPermission>()
        where TPermission : Permissions.BasePermission, new()
    {
        return IsAskedAgain(typeof(TPermission).Name);
    }

    // For ISimulatedWatch. Only a location can be Limited or Disabled.
    public bool? IsAllowed(string permission)
    {
        return _questions.ContainsKey(permission) ? Answer is not (PermissionStatus.Denied or PermissionStatus.Restricted) : null;
    }

    public bool Ask(string permission)
    {
        var isShown = IsAllowed(permission) is null || IsAskedAgain(permission);
        if (isShown)
        {
            CountQuestion(permission);
        }

        Log(permission, IsAllowed(permission) == true ? PermissionStatus.Granted : PermissionStatus.Denied);
        return isShown;
    }

    private void CountQuestion(string permission)
    {
        _questions.AddOrUpdate(permission, 1, (_, count) => count + 1);
    }

    private void Log(string permission, PermissionStatus status)
    {
        loggers.CreateLogger("Watchious.Preview").LogInformation("The app asks for {Permission}: {Status}", permission, status);
    }

    // As on a watch: only Wear OS asks a second time.
    private bool IsAskedAgain(string permission)
    {
        return watch.Platform == PreviewPlatform.WearOS
            && Answer == PermissionStatus.Denied
            && _questions.GetValueOrDefault(permission) == 1;
    }

    private PermissionStatus GetStatus(string permission)
    {
        // These two hold before the app asks as well.
        return _questions.ContainsKey(permission) || Answer is PermissionStatus.Disabled or PermissionStatus.Restricted
            ? Answer
            : PermissionStatus.Unknown;
    }
}
