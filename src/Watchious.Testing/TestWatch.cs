using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;
using Watchious.Hosting;
using Watchious.Preview;

namespace Watchious.Testing;

/// <summary>An app that runs in the test's process, without a watch or a window.</summary>
/// <remarks>
/// <code>
/// await using var watch = await TestWatch.StartAsync(WatchiousProgram.CreateWatchiousApp);
/// await watch.Find&lt;Button&gt;("+1").TapAsync();
/// watch.Find&lt;Label&gt;("Count: 1");
/// </code>
/// The watch APIs are the preview's stand-ins, which Device sets. Each TestWatch is a new one: nothing that an earlier app
/// stored is on it.
/// </remarks>
public sealed class TestWatch : WatchScreen
{
    private readonly WatchiousApp _app;
    private readonly PreviewWatch _watch;
    private readonly PreviewLocalNotifications _notifications;
    private readonly Host _host;
    private readonly DirectoryInfo _files = Directory.CreateTempSubdirectory("watchious-test-");
    private readonly List<HapticFeedback> _haptics = [];

    private TestWatch(Func<WatchiousApp> createApp, TestWatchOptions options)
        : base(options)
    {
        _host = new Host(this);
        Device = options.Device;
        var platform = options.Platform == WatchPlatform.watchOS ? PreviewPlatform.watchOS : PreviewPlatform.WearOS;
        _watch = new PreviewWatch(platform)
        {
            Settings = Device.Connect(this),
            Language = PreviewWatch.ParseLanguage(options.Language),
            Storage = new PreviewStorage(_files.FullName),
            AppAssembly = createApp.Method.Module.Assembly,
            SimulationDirectory = options.SimulationDirectory,
        };
        _watch.HapticPlayed += OnHapticPlayed;
        _app = RunInItsLanguage(() =>
        {
            using (WatchiousPlatform.ConfigureServices(AddStandIns, services => AddTestServices(services, options)))
            {
                return createApp();
            }
        });
        _notifications = _app.Services.GetRequiredService<PreviewLocalNotifications>();
        Phone = new TestPhone(_app.Services.GetRequiredService<SimulatedPhone>(), action => RunInItsLanguage(() =>
        {
            action();
            return true;
        }));
    }

    /// <summary>The app's services.</summary>
    public IServiceProvider Services => _app.Services;

    /// <summary>What the watch APIs tell the app, which a test can change.</summary>
    public TestDevice Device { get; }

    /// <summary>The phone with its app.</summary>
    public TestPhone Phone { get; }

    /// <summary>What the app played through IHaptics, the oldest first.</summary>
    public IReadOnlyList<HapticFeedback> Haptics => Read<IReadOnlyList<HapticFeedback>>(() => [.. _haptics]);

    /// <summary>What the app's ILocalNotifications shows now.</summary>
    public IReadOnlyList<TestNotification> Notifications => [.. _notifications.Shown.Select(notification => new TestNotification(this, notification))];

    /// <summary>Starts the app. As long as a page still loads, it shows what the user would see meanwhile.</summary>
    /// <param name="createApp">Creates the app, such as WatchiousProgram.CreateWatchiousApp.</param>
    /// <param name="options">The watch and how to start the app.</param>
    /// <returns>The watch, once the app's first page is there, or the one of the options' Route.</returns>
    public static async Task<TestWatch> StartAsync(Func<WatchiousApp> createApp, TestWatchOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(createApp);
        options ??= new TestWatchOptions();
        var watch = new TestWatch(createApp, options);
        try
        {
            await watch.ShowAsync(options.Timeout);
        }
        catch
        {
            await watch.DisposeAsync();
            throw;
        }

        return watch;
    }

    /// <inheritdoc />
    public override async ValueTask DisposeAsync()
    {
        await _app.DisposeAsync();
        _watch.HapticPlayed -= OnHapticPlayed;
        Phone.Disconnect();
        try
        {
            _files.Delete(recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The app has a file open still. The computer clears its temporary folder.
        }
    }

    /// <summary>The user presses an extra button of a Wear OS watch (IHardwareButtons).</summary>
    /// <param name="button">The button, one of the first TestDevice.HardwareButtonCount.</param>
    /// <returns>Whether the app has used the press, once it is done with it. False while the app isn't on the screen.</returns>
    /// <exception cref="InvalidOperationException">The watch doesn't have the button.</exception>
    public async Task<bool> PressHardwareButtonAsync(HardwareButton button)
    {
        var buttons = Services.GetRequiredService<PreviewHardwareButtons>();
        if (!buttons.Buttons.Any(info => info.Button == button))
        {
            throw new InvalidOperationException($"The watch has no {button}: only a Wear OS one has as many extra buttons as its Device's HardwareButtonCount says.");
        }

        UseItsLanguage();
        var isHandled = buttons.Press(button);
        await _app.SettleAsync(Task.CompletedTask);
        Read(ThrowIfFailed);
        return isHandled;
    }

    internal void OnDeviceChanged(PreviewSettings settings)
    {
        RunInItsLanguage(() => _watch.Settings = settings);
    }

    internal async Task AnswerNotificationAsync(int id, string? actionId, string? text)
    {
        if (!_notifications.Shown.Any(notification => notification.Id == id))
        {
            throw new InvalidOperationException($"The notification {id} is no longer on the watch.");
        }

        UseItsLanguage();
        var route = _notifications.Answer(new PreviewNotificationAnswer(id, actionId, text, IsDismissed: false));
        await _app.SettleAsync(route is null ? Task.CompletedTask : _app.OpenRouteAsync(route));
        Read(ThrowIfFailed);
    }

    private protected override async Task<EventAnswer> DispatchAsync(ulong eventHandlerId, string eventName, string? value)
    {
        UseItsLanguage();
        try
        {
            var rest = await _app.SettleAsync(_app.DispatchEventAsync(eventHandlerId, eventName, value));
            return new EventAnswer(null, rest);
        }
        catch (ArgumentException exception)
        {
            return new EventAnswer(exception.Message, Task.CompletedTask);
        }
    }

    private protected override async Task<bool> TryOpenRouteAsync(string route)
    {
        if (!_app.HasPage(route))
        {
            return false;
        }

        UseItsLanguage();
        await _app.SettleAsync(_app.OpenRouteAsync(route));
        return true;
    }

    private async Task ShowAsync(TimeSpan timeout)
    {
        UseItsLanguage();
        // On the thread pool, as on a watch: a page's own work mustn't hold up the test.
        await _app.SettleAsync(Task.Run(() => _app.StartAsync(_host)));
        await ShowFirstPageAsync(timeout);
    }

    private void AddStandIns(IServiceCollection services)
    {
        PreviewEssentials.AddTo(services, _watch);
        // Only what the test asks for in ConfigureServices.
        services.AddLogging(logging => logging.ClearProviders());
        services.AddSingleton(new PlatformBuild(IsDebug: true));
    }

    private void AddTestServices(IServiceCollection services, TestWatchOptions options)
    {
        services.AddSingleton<IWatchiousErrorHandler>(_host);
        options.ConfigureServices?.Invoke(services);
    }

    private void OnHapticPlayed(HapticFeedback feedback)
    {
        lock (Lock)
        {
            _haptics.Add(feedback);
        }
    }

    private T RunInItsLanguage<T>(Func<T> action)
    {
        var culture = CultureInfo.CurrentCulture;
        var uiCulture = CultureInfo.CurrentUICulture;
        UseItsLanguage();
        try
        {
            return action();
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }

    // For the calling method and what it starts: the test itself, and others beside it, have their own.
    private void UseItsLanguage()
    {
        if (_watch.Language is not null)
        {
            CultureInfo.CurrentCulture = _watch.Language;
            CultureInfo.CurrentUICulture = _watch.Language;
        }
    }

    // The app waits for the watch to have scrolled, which is at once here.
    private void AnswerScrollRequests()
    {
        foreach (var request in Read(TakeScrollRequests))
        {
            _ = Task.Run(() => AnswerAsync(request));
        }
    }

    private async Task AnswerAsync(ScrollRequest request)
    {
        try
        {
            if (request.Virtualize is not null)
            {
                await UseAsync(request.Virtualize, "range", request.ShownRows);
            }

            await UseAsync(request.Node, request.EventName, request.Id);
        }
        catch (Exception exception) when (exception is InvalidOperationException or KeyNotFoundException or AppErrorException)
        {
            // The control has gone, or the page has failed, which the test hears of with its next call.
        }
    }

    private sealed class Host(TestWatch watch) : IWatchiousHost, IWatchiousErrorHandler
    {
        public Task ApplyPatches(ReadOnlySpan<byte> patches)
        {
            watch.ApplyPatches(patches);
            watch.AnswerScrollRequests();
            return Task.CompletedTask;
        }

        // It is an IWatchiousErrorHandler as well, which gets every exception, also those that a page shows itself.
        public void ReportError(Exception exception)
        {
        }

        public void OnUnhandledException(Exception exception)
        {
            watch.AddError(exception);
        }
    }
}
