using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Glance;

// Where the app's face is: on the watch, or nowhere in the preview, live mode and tests.
internal interface IWatchFaceBackend
{
    bool IsSupported { get; }

    Task<WatchFaceState> GetStateAsync();

    // Does nothing for a face that is there.
    Task InstallAsync();

    // Active, or Installed when the watch refuses.
    Task<WatchFaceState> ActivateAsync();
}

internal sealed class WatchFace(IPermissions permissions, IWatchFaceBackend backend) : IWatchFace
{
    // The version of the Watch Face Format from the project (Kebechet.Watchious.Glance.WatchFace.targets). Null without a face, and where
    // nothing was built with it, as in a test.
    public static int? FormatVersion { get; } =
        AppContext.GetData("Watchious.WatchFace") is string version ? int.Parse(version, CultureInfo.InvariantCulture) : null;

    public static IWatchFaceBackend CreateBackend(IServiceProvider services)
    {
#if ANDROID
        if (FormatVersion is null)
        {
            services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(IWatchFace))
                .LogWarning("The watch can't have the app's watch face: its project has no <WatchiousWatchFace>.");
            return new NoWatchFace();
        }

        return new WearOS.WearOSWatchFace(FormatVersion.Value);
#else
        // The watchOS build runs .NET for iOS's runtime, which reports iOS.
        return OperatingSystem.IsIOS() || services.GetService<ISimulatedWatch>()?.IsAppleWatch == true
            ? new NoWatchFace()
            : new SimulatedWatchFaceBackend(services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(IWatchFace)));
#endif
    }

    public async Task<WatchFaceState> GetStateAsync(CancellationToken cancellationToken = default)
    {
        return backend.IsSupported ? await backend.GetStateAsync().WaitAsync(cancellationToken) : WatchFaceState.NotSupported;
    }

    public async Task<bool> ActivateAsync(CancellationToken cancellationToken = default)
    {
        if (!backend.IsSupported)
        {
            throw new FeatureNotSupportedException("The watch takes no watch faces from apps. Wear OS does from version 6 on.");
        }

        var state = await backend.GetStateAsync().WaitAsync(cancellationToken);
        if (state == WatchFaceState.Active)
        {
            return true;
        }

        // Before the question, so that the user finds it in the watch's list also after a no.
        if (state == WatchFaceState.NotInstalled)
        {
            await backend.InstallAsync().WaitAsync(cancellationToken);
        }

        var status = await permissions.RequestAsync<SetWatchFace>().WaitAsync(cancellationToken);
        if (status != PermissionStatus.Granted)
        {
            return false;
        }

        state = await backend.ActivateAsync().WaitAsync(cancellationToken);
        return state == WatchFaceState.Active;
    }

    private sealed class SetWatchFace : Permissions.AndroidPermission
    {
        public override IReadOnlyCollection<string> RequiredPermissions => ["com.google.wear.permission.SET_PUSHED_WATCH_FACE_AS_ACTIVE"];
    }
}

internal sealed class NoWatchFace : IWatchFaceBackend
{
    public bool IsSupported => false;

    public Task<WatchFaceState> GetStateAsync()
    {
        return Task.FromResult(WatchFaceState.NotSupported);
    }

    public Task InstallAsync()
    {
        return Task.CompletedTask;
    }

    public Task<WatchFaceState> ActivateAsync()
    {
        return Task.FromResult(WatchFaceState.NotSupported);
    }
}

// Remembers what a watch would. Nobody draws the face there.
internal sealed class SimulatedWatchFaceBackend(ILogger logger) : IWatchFaceBackend
{
    private WatchFaceState _state = WatchFaceState.Installed;

    public bool IsSupported => true;

    public Task<WatchFaceState> GetStateAsync()
    {
        return Task.FromResult(_state);
    }

    public Task InstallAsync()
    {
        return Task.CompletedTask;
    }

    public Task<WatchFaceState> ActivateAsync()
    {
        _state = WatchFaceState.Active;
        logger.LogInformation("The app's watch face would be on the watch now. Only a watch draws it.");
        return Task.FromResult(_state);
    }
}
