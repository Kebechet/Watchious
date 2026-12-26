using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Navigation;

namespace Watchious.Hosting;

public sealed class WatchiousAppBuilder
{
    private readonly List<PageRoute> _routes = [];
    private readonly WatchiousTheme _theme = new();
    private readonly List<Action<NotificationOptions, IServiceProvider>> _notificationConfigurations = [];
    private readonly BackgroundTaskRegistry _backgroundTasks = new();

    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
    private Type? _rootComponentType;

    internal WatchiousAppBuilder()
    {
        Services.AddLogging();
        // IStringLocalizer<T>, for the texts in an app's resx files.
        Services.AddLocalization();
        Logging = new LoggingBuilder(Services);
        WatchiousPlatform.AddServices(Services);
    }

    public IServiceCollection Services { get; } = new ServiceCollection();

    // The app's log providers and levels, as MauiAppBuilder.Logging. Any page or service injects ILogger<T>.
    public ILoggingBuilder Logging { get; }

    // The root page.
    public WatchiousAppBuilder UseWatchiousApp<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TApp>()
        where TApp : IComponent
    {
        _rootComponentType = typeof(TApp);
        return this;
    }

    // The @page directives of the root page's assembly are added by Watchious's source generator. This adds a route
    // by hand, for example for a page in another assembly.
    public WatchiousAppBuilder AddRoute<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPage>(string template)
        where TPage : IComponent
    {
        _routes.Add(new PageRoute(RouteTemplate.Parse(template), typeof(TPage)));
        return this;
    }

    // The app's defaults, such as the background of every page that sets none (WatchiousTheme). An app that registers
    // its own ITheme in Services gets that one instead, and this one goes unused.
    public WatchiousAppBuilder ConfigureTheme(Action<WatchiousTheme> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        configure(_theme);
        return this;
    }

    // Watchious's own texts, such as "Something went wrong", in the app's words and languages: the ones that the resx files of T have
    // under names such as Watchious.Error (README, "Localization"). The others stay in English.
    public WatchiousAppBuilder UseWatchiousTexts<T>()
    {
        Services.AddSingleton(services =>
        {
            var localizer = services.GetRequiredService<IStringLocalizer<T>>();
            return new WatchiousTexts(name =>
            {
                var text = localizer[name];
                return text.ResourceNotFound ? null : text.Value;
            });
        });
        return this;
    }

    // The actions of the app's notifications (ILocalNotifications):
    //     builder.ConfigureNotifications(notifications => notifications
    //         .AddCategory("reminder", new NotificationAction("done", "Done"), new NotificationAction("snooze", "Snooze")));
    public WatchiousAppBuilder ConfigureNotifications(Action<NotificationOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        return ConfigureNotifications((notifications, _) => configure(notifications));
    }

    // With the app's services, such as the IStringLocalizer<T> of the actions' texts. Runs again when the user changes the
    // watch's language while the app runs.
    public WatchiousAppBuilder ConfigureNotifications(Action<NotificationOptions, IServiceProvider> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        _notificationConfigurations.Add(configure);
        return this;
    }

    // Work that the app does while it is closed, once IBackgroundTasks.Schedule asks for it with this id.
    public WatchiousAppBuilder AddBackgroundTask<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TTask>(string id)
        where TTask : class, IBackgroundTask
    {
        _backgroundTasks.Add(id, services => services.GetRequiredService<TTask>());
        Services.TryAddTransient<TTask>();
        return this;
    }

    // Hears how each transfer of IBackgroundTransfers ended.
    public WatchiousAppBuilder AddBackgroundTransferHandler<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler>()
        where THandler : class, IBackgroundTransferHandler
    {
        Services.AddTransient<IBackgroundTransferHandler, THandler>();
        return this;
    }

    public WatchiousApp Build()
    {
        if (_rootComponentType is null)
        {
            throw new InvalidOperationException("Call UseWatchiousApp<TApp>() before Build().");
        }

        var rootComponentType = _rootComponentType;
        var addedRoutes = _routes.ToArray();
        var routes = new RouteTable(() => [.. addedRoutes, .. ReadGeneratedRoutes(rootComponentType.Assembly)]);
        Services.TryAddSingleton(new PlatformBuild(IsDebug: false));
        Services.AddSingleton<ErrorReporter>();
        Services.AddSingleton(services => new WatchEvents(services.GetRequiredService<ErrorReporter>().ReportFromEventHandler));
        Services.AddSingleton(services => new NotificationOptions(
            notifications => _notificationConfigurations.ForEach(configure => configure(notifications, services))));
        Services.TryAddSingleton(new WatchiousTexts());
        Services.AddSingleton(_backgroundTasks);
        Services.AddSingleton(services => new NotificationResponses(
            services, services.GetRequiredService<WatchEvents>(), services.GetRequiredService<ErrorReporter>().ReportFromEventHandler));
        Services.AddSingleton(services => new BackgroundTransferResults((result, cancellationToken) => HandleTransferAsync(services, result, cancellationToken)));
        Services.AddSingleton<AmbientCascade>();
        Services.AddCascadingValue(services => services.GetRequiredService<AmbientCascade>().Source);
        Services.TryAddSingleton(_theme);
        Services.TryAddSingleton<ITheme>(services => services.GetRequiredService<WatchiousTheme>());
        Services.AddSingleton(services => new NavigationService(
            rootComponentType,
            routes,
            services.GetRequiredService<WatchEvents>(),
            services.GetRequiredService<ILogger<NavigationService>>()));
        Services.AddSingleton<INavigation>(services => services.GetRequiredService<NavigationService>());
        Services.AddSingleton<DialogService>();
        Services.TryAddSingleton<IDialogService>(services => services.GetRequiredService<DialogService>());
        Services.TryAddSingleton<ILaunchRouteHandler, RootLaunchRouteHandler>();
        WatchiousPlatform.ReplaceServices(Services);
        var provider = Services.BuildServiceProvider();
        // A mistake in them fails here, as one in the rest of the builder does.
        provider.GetRequiredService<NotificationOptions>();
        return new WatchiousApp(provider);
    }

    private static async Task HandleTransferAsync(IServiceProvider services, BackgroundTransferResult result, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = services.CreateAsyncScope();
            foreach (var handler in scope.ServiceProvider.GetServices<IBackgroundTransferHandler>())
            {
                await handler.OnFinishedAsync(result, cancellationToken);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            services.GetRequiredService<ErrorReporter>().ReportFromEventHandler(nameof(IBackgroundTransferHandler), exception);
        }
    }

    private List<PageRoute> ReadGeneratedRoutes(Assembly assembly)
    {
        _routes.Clear();
        foreach (var attribute in assembly.GetCustomAttributes<WatchiousRoutesAttribute>())
        {
            var routes = (IWatchiousRoutes)Activator.CreateInstance(attribute.RoutesType)!;
            routes.AddTo(this);
        }

        return _routes;
    }

    private sealed class LoggingBuilder(IServiceCollection services) : ILoggingBuilder
    {
        public IServiceCollection Services => services;
    }
}
