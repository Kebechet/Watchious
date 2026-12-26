using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;
using Watchious.Navigation;

namespace Watchious.Hosting;

public sealed class WatchiousApp : IAsyncDisposable
{
    // Long enough for work of the app's own, such as reading a file, and short enough to wait for at each open dialog.
    private static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(100);

    private readonly ServiceProvider _services;
    private readonly NavigationService _navigation;
    private readonly ErrorReporter _errors;
    private readonly Lock _servicesLock = new();
    private readonly SemaphoreSlim _hostLock = new(1, 1);

    private Task? _servicesStart;
    private IWatchiousHost? _host;
    private WatchiousRenderer? _renderer;
    private InspectorHost? _inspector;
    private IHostedService[] _hostedServices = [];
    private string? _waitingRoute;

    internal WatchiousApp(ServiceProvider services)
    {
        _services = services;
        _navigation = services.GetRequiredService<NavigationService>();
        _errors = services.GetRequiredService<ErrorReporter>();
    }

    public IServiceProvider Services => _services;

    private ILaunchRouteHandler LaunchRouteHandler => _services.GetRequiredService<ILaunchRouteHandler>();

    // The http:// address of a Watchious inspector to mirror the app to. The platform hosts set it: watchOS from the
    // launch argument --watchious-inspector=..., Wear OS from the watchious_inspector intent extra in debuggable
    // builds only. Set before StartAsync.
    public Uri? InspectorUrl { get; set; }

    public static WatchiousAppBuilder CreateBuilder()
    {
        return new WatchiousAppBuilder();
    }

    // Starts the services added with AddHostedService, as in an ASP.NET Core app, once: before the app's first page, such
    // as Watchious.Messaging's connection to the phone, which has to listen before any page asks for it. StartAsync does
    // it too. A platform that runs the app without a screen (Wear OS) calls it when the app's process starts.
    public Task StartServicesAsync()
    {
        lock (_servicesLock)
        {
            return _servicesStart ??= StartHostedServicesAsync();
        }
    }

    // Shows the app on a host. On one at a time: a new one takes the app over from the last, with its services and its
    // stack of pages as they were, as when Wear OS opens another activity. The pages themselves are created anew.
    public async Task StartAsync(IWatchiousHost host)
    {
        Task rendering;
        await _hostLock.WaitAsync();
        try
        {
            if (ReferenceEquals(_host, host))
            {
                throw new InvalidOperationException("The app is already started on this host.");
            }

            await LeaveHostAsync();
            _host = host;
            var loggerFactory = _services.GetRequiredService<ILoggerFactory>();
            if (InspectorUrl is not null)
            {
                _inspector = new InspectorHost(host, InspectorUrl, this, loggerFactory.CreateLogger<InspectorHost>());
                loggerFactory.AddProvider(new InspectorLoggerProvider(_inspector));
                host = _inspector;
            }

            _errors.Inspector = _inspector;
            _errors.Host = host;
            await StartServicesAsync();
            // A tap on a page under the top one, or under a dialog, came before that reached the screen (WatchiousNavigationRoot).
            _renderer = new WatchiousRenderer(_services, loggerFactory, new ReportingHost(host, this))
            {
                CoveringElementTypes = ["Page", "Dialog"],
                TextElementTypes = ["Label"],
                RunEventHandlerAsync = _navigation.RunEventHandlerAsync,
            };
            _navigation.Start(_renderer.Dispatcher);
            rendering = _renderer.AddRootComponentAsync(typeof(WatchiousNavigationRoot));
            var route = _waitingRoute;
            _waitingRoute = null;
            if (route is not null)
            {
                rendering = Task.WhenAll(rendering, LaunchRouteHandler.OpenAsync(route));
            }
        }
        finally
        {
            _hostLock.Release();
        }

        // Outside the lock: a page whose OnInitializedAsync goes on and on must not hold up DetachAsync, nor the next route.
        await rendering;
    }

    // The page that something outside the app asks for, which the ILaunchRouteHandler opens: a tapped notification, a push,
    // a link. Takes a route ("/detail/7") or a link to one (myapp://detail/7, https://example.com/detail/7), and ignores
    // what isn't a page of the app. Without a screen the route waits for one, and there for the root page to be rendered.
    public async Task OpenRouteAsync(string routeOrLink)
    {
        ArgumentNullException.ThrowIfNull(routeOrLink);
        var route = LaunchRoute.Parse(routeOrLink);
        if (route is null || !_navigation.HasPage(route))
        {
            _services.GetRequiredService<ILogger<WatchiousApp>>()
                .LogInformation("The app was asked to open {Route}, which is none of its pages.", routeOrLink);
            return;
        }

        Task opening;
        await _hostLock.WaitAsync();
        try
        {
            if (_renderer is null)
            {
                _waitingRoute = route;
                return;
            }

            // Inside the lock, so that a route that came later can't open first and then be replaced by this one.
            opening = LaunchRouteHandler.OpenAsync(route);
        }
        finally
        {
            _hostLock.Release();
        }

        await opening;
    }

    // For the hosts: the open pages and what they keep (IPageState), for RestoreState in the next process. Null when there is
    // nothing to keep. A host calls it on any thread whenever the watch may end the app.
    public string? SaveState()
    {
        return _navigation.Save();
    }

    // For the hosts, before StartAsync. Does nothing in an app that has shown its pages already.
    public void RestoreState(string state)
    {
        ArgumentNullException.ThrowIfNull(state);
        _navigation.Restore(state);
    }

    // For the hosts: runs a background task of the app (WatchiousAppBuilder.AddBackgroundTask) and completes when it has, also
    // when it failed. Returns false when the app has no such task, which an older version of it may have scheduled.
    public async Task<bool> RunBackgroundTaskAsync(string id, CancellationToken cancellationToken)
    {
        var createTask = _services.GetRequiredService<BackgroundTaskRegistry>().Find(id);
        if (createTask is null)
        {
            return false;
        }

        try
        {
            await StartServicesAsync();
            await using var scope = _services.CreateAsyncScope();
            await createTask(scope.ServiceProvider).RunAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _services.GetRequiredService<ILogger<WatchiousApp>>().LogInformation("The watch stopped the background task {Id}.", id);
        }
        catch (Exception exception)
        {
            _errors.ReportFromEventHandler($"the background task {id}", exception);
        }

        return true;
    }

    // Takes the app off a host that goes away, such as a destroyed activity: its pages are disposed, while the app and its
    // services live on. Does nothing when the app is on another host by now.
    public async Task DetachAsync(IWatchiousHost host)
    {
        await _hostLock.WaitAsync();
        try
        {
            if (ReferenceEquals(_host, host))
            {
                await LeaveHostAsync();
            }
        }
        finally
        {
            _hostLock.Release();
        }
    }

    public Task DispatchEventAsync(ulong eventHandlerId, string eventName, string? value)
    {
        if (_renderer is null)
        {
            throw new InvalidOperationException("The app isn't on a host: start it before dispatching events.");
        }

        _inspector?.ReportEvent(eventHandlerId, eventName, value);
        return _renderer.DispatchNativeEventAsync(eventHandlerId, eventName, value);
    }

    // For tests: completes once the app has done what the work makes it do, or waits for something itself, such as the user's
    // answer to a dialog. Work that goes on then reports its failure to the app.
    internal async Task SettleAsync(Task work)
    {
        await Task.WhenAny(work, Task.Delay(SettleTime));
        // What waits for its turn, such as a page that another thread told of a change, or the work itself in a busy app.
        var renderer = _renderer;
        if (renderer is not null)
        {
            await renderer.Dispatcher.InvokeAsync(() => { });
        }

        if (work.IsCompleted)
        {
            await work;
        }
        else
        {
            _ = ObserveAsync(work);
        }
    }

    // For tests.
    internal bool HasPage(string routeOrLink)
    {
        var route = LaunchRoute.Parse(routeOrLink);
        return route is not null && _navigation.HasPage(route);
    }

    // For an exception nothing in the app caught, such as one from StartAsync or DispatchEventAsync: it is logged, the
    // app's IWatchiousErrorHandlers get it, and the host shows it. The renderer reports its own.
    public void ReportError(Exception exception)
    {
        _errors.ReportUnhandled(exception);
    }

    public async ValueTask DisposeAsync()
    {
        await _hostLock.WaitAsync();
        try
        {
            await LeaveHostAsync();
            for (var index = _hostedServices.Length - 1; index >= 0; index--)
            {
                await _hostedServices[index].StopAsync(CancellationToken.None);
            }

            _hostedServices = [];
        }
        finally
        {
            _hostLock.Release();
            await _services.DisposeAsync();
        }
    }

    private async Task ObserveAsync(Task work)
    {
        try
        {
            await work;
        }
        catch (Exception exception)
        {
            ReportError(exception);
        }
    }

    private async Task StartHostedServicesAsync()
    {
        _hostedServices = [.. _services.GetServices<IHostedService>()];
        foreach (var hostedService in _hostedServices)
        {
            await hostedService.StartAsync(CancellationToken.None);
        }
    }

    private async Task LeaveHostAsync()
    {
        var renderer = _renderer;
        var inspector = _inspector;
        _renderer = null;
        _inspector = null;
        if (renderer is not null)
        {
            await renderer.DisposeAsync();
        }

        if (inspector is not null)
        {
            await inspector.DisposeAsync();
        }

        _errors.Inspector = null;
        _errors.Host = null;
        _host = null;
    }

    private sealed class ReportingHost(IWatchiousHost host, WatchiousApp app) : IWatchiousHost
    {
        public Task ApplyPatches(ReadOnlySpan<byte> patches)
        {
            return host.ApplyPatches(patches);
        }

        public void ReportError(Exception exception)
        {
            app.ReportError(exception);
        }
    }
}
