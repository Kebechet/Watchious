using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Preview;

// Answers for the user, with what is picked on the page. Nothing is asked before when the page is loaded, so that a page of the
// app that explains and asks shows each step. What the page picks later holds for what the app has asked too, as a change in
// the watch's settings does.
internal sealed class PreviewPermissions(PreviewWatch watch, ILoggerFactory loggers) : IPermissions
{
    private readonly ConcurrentDictionary<Type, int> _questions = new();

    private PermissionStatus Answer => watch.Settings.PermissionAnswer;

    public Task<PermissionStatus> CheckStatusAsync<TPermission>()
        where TPermission : Permissions.BasePermission, new()
    {
        return Task.FromResult(GetStatus(typeof(TPermission)));
    }

    public Task<PermissionStatus> RequestAsync<TPermission>()
        where TPermission : Permissions.BasePermission, new()
    {
        if (GetStatus(typeof(TPermission)) is PermissionStatus.Unknown or PermissionStatus.Denied)
        {
            _questions.AddOrUpdate(typeof(TPermission), 1, (_, count) => count + 1);
        }

        var status = GetStatus(typeof(TPermission));
        loggers.CreateLogger("Watchious.Preview").LogInformation("The app asks for {Permission}: {Status}", typeof(TPermission).Name, status);
        return Task.FromResult(status);
    }

    // As on a watch: only Wear OS asks a second time.
    public bool ShouldShowRationale<TPermission>()
        where TPermission : Permissions.BasePermission, new()
    {
        return watch.Platform == PreviewPlatform.WearOS
            && Answer == PermissionStatus.Denied
            && _questions.GetValueOrDefault(typeof(TPermission)) == 1;
    }

    private PermissionStatus GetStatus(Type permission)
    {
        // These two hold before the app asks as well.
        return _questions.ContainsKey(permission) || Answer is PermissionStatus.Disabled or PermissionStatus.Restricted
            ? Answer
            : PermissionStatus.Unknown;
    }
}
