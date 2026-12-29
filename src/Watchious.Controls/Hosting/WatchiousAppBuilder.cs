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

/// <summary>
/// Builds a WatchiousApp, as MAUI's MauiAppBuilder does a MauiApp: its root page, services, theme, notifications and background
/// work.
/// </summary>
public sealed class WatchiousAppBuilder
{
    private readonly List<PageRoute> _routes = [];
    private readonly WatchiousTheme _theme = new();
    private readonly FontCollection _fonts = new();
    private readonly List<Action<NotificationOptions, IServiceProvider>> _notificationConfigurations = [];
    private readonly BackgroundTaskRegistry _backgroundTasks = new();
    private readonly List<NotificationViewSettings> _notificationViews = [];
    private readonly Dictionary<string, RenderFragment<NotificationContent>> _notificationViewTypes = [];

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

    /// <summary>The app's services. Pages get them with @inject, other services in their constructor.</summary>
    public IServiceCollection Services { get; } = new ServiceCollection();

    /// <summary>
    /// The app's log providers and levels, as MauiAppBuilder.Logging. Any page or service injects ILogger&lt;T&gt;.
    /// </summary>
    public ILoggingBuilder Logging { get; }

    /// <summary>Sets the root page.</summary>
    /// <returns>The same builder.</returns>
    public WatchiousAppBuilder UseWatchiousApp<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TApp>()
        where TApp : IComponent
    {
        _rootComponentType = typeof(TApp);
        return this;
    }

    /// <summary>Adds a page by hand, for example one in another assembly.</summary>
    /// <remarks>The @page directives of the root page's assembly are added by Watchious's source generator.</remarks>
    /// <param name="template">The route, as in an @page directive.</param>
    /// <returns>The same builder.</returns>
    public WatchiousAppBuilder AddRoute<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPage>(string template)
        where TPage : IComponent
    {
        _routes.Add(new PageRoute(RouteTemplate.Parse(template), typeof(TPage)));
        return this;
    }

    /// <summary>Sets the app's defaults, such as the background of every page that sets none (WatchiousTheme).</summary>
    /// <remarks>An app that registers its own ITheme in Services gets that one instead, and this one goes unused.</remarks>
    /// <param name="configure">Changes the theme.</param>
    /// <returns>The same builder.</returns>
    public WatchiousAppBuilder ConfigureTheme(Action<WatchiousTheme> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        configure(_theme);
        return this;
    }

    /// <summary>Adds the app's own fonts, which the FontFamily of a Label, a Button or a NavigationLink names.</summary>
    /// <remarks>
    /// The files are in the project's Resources/Fonts.
    /// <code>
    /// builder.ConfigureFonts(fonts =&gt; fonts.AddFont("Inter-Regular.ttf", "Inter"));
    /// </code>
    /// </remarks>
    /// <param name="configure">Adds them.</param>
    /// <returns>The same builder.</returns>
    public WatchiousAppBuilder ConfigureFonts(Action<FontCollection> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        configure(_fonts);
        return this;
    }

    /// <summary>
    /// Shows Watchious's own texts, such as "Something went wrong", in the app's words and languages: the ones that the resx
    /// files of T have under names such as Watchious.Error (README, "Localization").
    /// </summary>
    /// <remarks>The others stay in English.</remarks>
    /// <returns>The same builder.</returns>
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

    /// <summary>Sets the actions and the kinds of the app's notifications (ILocalNotifications).</summary>
    /// <remarks>
    /// <code>
    /// builder.ConfigureNotifications(notifications =&gt; notifications
    ///     .AddCategory("reminder", new NotificationAction("done", "Done"), new NotificationAction("snooze", "Snooze")));
    /// </code>
    /// </remarks>
    /// <param name="configure">Adds them.</param>
    /// <returns>The same builder.</returns>
    public WatchiousAppBuilder ConfigureNotifications(Action<NotificationOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        return ConfigureNotifications((notifications, _) => configure(notifications));
    }

    /// <summary>
    /// Sets the actions and the kinds of the app's notifications with the app's services, such as the IStringLocalizer&lt;T&gt;
    /// of the actions' texts. Runs again when the user changes the watch's language while the app runs.
    /// </summary>
    /// <param name="configure">Adds them.</param>
    /// <returns>The same builder.</returns>
    public WatchiousAppBuilder ConfigureNotifications(Action<NotificationOptions, IServiceProvider> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        _notificationConfigurations.Add(configure);
        return this;
    }

    /// <summary>
    /// Shows a component of the app's own in the notifications of a category on an Apple Watch, instead of their title and text.
    /// </summary>
    /// <remarks>
    /// <code>
    /// builder.ConfigureNotifications(notifications =&gt; notifications.AddCategory("break"));
    /// builder.AddNotificationView&lt;BreakOverView&gt;("break");
    /// </code>
    /// </remarks>
    /// <typeparam name="TView">The component.</typeparam>
    /// <param name="categoryId">The category (NotificationOptions.AddCategory), which may have no actions.</param>
    /// <param name="isInteractive">Whether the view's own buttons and gestures work.</param>
    /// <returns>The same builder.</returns>
    /// <exception cref="ArgumentException">The category has one.</exception>
    public WatchiousAppBuilder AddNotificationView<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TView>(string categoryId, bool isInteractive = false)
        where TView : NotificationView
    {
        ArgumentException.ThrowIfNullOrEmpty(categoryId);
        var isAdded = _notificationViewTypes.TryAdd(categoryId, notification => content =>
        {
            content.OpenComponent<TView>(0);
            content.AddComponentParameter(1, nameof(NotificationView.Notification), notification);
            content.CloseComponent();
        });
        if (!isAdded)
        {
            throw new ArgumentException($"There is already a view for the notifications of the category '{categoryId}'.", nameof(categoryId));
        }

        _notificationViews.Add(new NotificationViewSettings(categoryId, isInteractive));
        return this;
    }

    /// <summary>
    /// Adds work that the app does while it is closed, once IBackgroundTasks.Schedule asks for it with this id.
    /// </summary>
    /// <param name="id">The task's id.</param>
    /// <returns>The same builder.</returns>
    public WatchiousAppBuilder AddBackgroundTask<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TTask>(string id)
        where TTask : class, IBackgroundTask
    {
        _backgroundTasks.Add(id, services => services.GetRequiredService<TTask>());
        Services.TryAddTransient<TTask>();
        return this;
    }

    /// <summary>Adds a class that hears how each transfer of IBackgroundTransfers ended.</summary>
    /// <returns>The same builder.</returns>
    public WatchiousAppBuilder AddBackgroundTransferHandler<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] THandler>()
        where THandler : class, IBackgroundTransferHandler
    {
        Services.AddTransient<IBackgroundTransferHandler, THandler>();
        return this;
    }

    /// <summary>Builds the app.</summary>
    /// <returns>The app, which the platform's host starts.</returns>
    /// <exception cref="InvalidOperationException">
    /// UseWatchiousApp hasn't named the root page, or AddNotificationView was given a category that ConfigureNotifications doesn't add.
    /// </exception>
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
        Services.AddSingleton(_fonts);
        Services.AddSingleton(_backgroundTasks);
        Services.AddSingleton(new NotificationViews(_notificationViews));
        Services.AddSingleton(new NotificationViewTypes(_notificationViewTypes));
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
        CheckNotificationViews(provider.GetRequiredService<NotificationOptions>());
        return new WatchiousApp(provider);
    }

    private void CheckNotificationViews(NotificationOptions options)
    {
        if (_notificationViews.Count > NotificationViews.MaximumCount)
        {
            throw new InvalidOperationException(
                $"The app has views for the notifications of {_notificationViews.Count} categories, and there can be {NotificationViews.MaximumCount} of them at most.");
        }

        var unknown = _notificationViews.FirstOrDefault(view => options.FindCategory(view.CategoryId) is null);
        if (unknown is not null)
        {
            throw new InvalidOperationException(
                $"There is no notification category '{unknown.CategoryId}' for its view. Add it with builder.ConfigureNotifications.");
        }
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
