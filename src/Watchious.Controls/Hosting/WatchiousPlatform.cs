using Microsoft.Extensions.DependencyInjection;

namespace Watchious.Hosting;

/// <summary>How a platform host adds its services, such as the watch APIs, to the app it creates.</summary>
/// <remarks>
/// <code>
/// using (WatchiousPlatform.ConfigureServices(AddPlatformServices)) { app = CreateWatchiousApp(); }
/// </code>
/// Every builder created inside the using gets them first, so the app's own registrations can replace them. It is an AsyncLocal
/// rather than a static, so apps created elsewhere at the same time (tests, a preview) don't get them.
/// </remarks>
public static class WatchiousPlatform
{
    private static readonly AsyncLocal<Action<IServiceCollection>?> _configureServices = new();
    private static readonly AsyncLocal<Action<IServiceCollection>?> _replaceServices = new();

    /// <summary>Adds services to every app that is built until the result is disposed.</summary>
    /// <param name="configureServices">Adds them.</param>
    /// <returns>Ends it when disposed.</returns>
    public static IDisposable ConfigureServices(Action<IServiceCollection> configureServices)
    {
        return ConfigureServices(configureServices, null);
    }

    // For tests, whose replacements come after the app's own registrations and win.
    internal static IDisposable ConfigureServices(Action<IServiceCollection> configureServices, Action<IServiceCollection>? replaceServices)
    {
        var scope = new Scope(_configureServices.Value, _replaceServices.Value);
        _configureServices.Value = configureServices;
        _replaceServices.Value = replaceServices;
        return scope;
    }

    internal static void AddServices(IServiceCollection services)
    {
        _configureServices.Value?.Invoke(services);
    }

    internal static void ReplaceServices(IServiceCollection services)
    {
        _replaceServices.Value?.Invoke(services);
    }

    private sealed class Scope(Action<IServiceCollection>? configureServices, Action<IServiceCollection>? replaceServices) : IDisposable
    {
        public void Dispose()
        {
            _configureServices.Value = configureServices;
            _replaceServices.Value = replaceServices;
        }
    }
}
