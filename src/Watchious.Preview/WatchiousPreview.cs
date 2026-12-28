using System.Diagnostics;
using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Watchious.Hosting;

namespace Watchious.Preview;

/// <summary>How the preview runs.</summary>
public sealed class WatchiousPreviewOptions
{
    /// <summary>The preview's address. http://localhost:5290 by default.</summary>
    public string Url { get; set; } = "http://localhost:5290";

    /// <summary>
    /// Whether the browser opens the preview's page, unless one is open already, and the sign-in page of an app (IWebAuthenticator).
    /// True by default.
    /// </summary>
    public bool OpenBrowser { get; set; } = true;

    /// <summary>Where the app's images (Resources/Images) are; Watchious.Sdk copies them next to the preview.</summary>
    public string ImagesDirectory { get; set; } = Path.Combine(AppContext.BaseDirectory, "Resources", "Images");

    /// <summary>Where the app's fonts (Resources/Fonts) are; Watchious.Sdk copies them next to the preview.</summary>
    public string FontsDirectory { get; set; } = Path.Combine(AppContext.BaseDirectory, "Resources", "Fonts");

    /// <summary>
    /// Where the routes are that the simulated watch's user can follow (*.gpx), and what its phone answers (phone.json).
    /// </summary>
    /// <remarks>The app project's folder Simulation; Watchious.Sdk copies it next to the preview.</remarks>
    public string SimulationDirectory { get; set; } = Path.Combine(AppContext.BaseDirectory, "Simulation");

    /// <summary>
    /// Ends the app's IRuntimeSession this long after its start, to try Expiring and Ended without waiting. Null: as on a
    /// watch.
    /// </summary>
    public TimeSpan? RuntimeSessionDuration { get; set; }
}

/// <summary>
/// Runs a Watchious app on the desktop: a local page renders it in a watch frame from the same patches the watch hosts get, and
/// sends taps back as events.
/// </summary>
/// <remarks>
/// Each page load starts a new instance of the app. The app runs in this process, so a .NET debugger stops in its pages and
/// services.
/// </remarks>
public static class WatchiousPreview
{
    private const string UrlsArgument = "--urls=";
    private const string SessionSecondsArgument = "--session-seconds=";

    /// <summary>Runs the preview, the inspector or live mode, by the arguments of the command line.</summary>
    /// <remarks>
    /// The generated Main of a Watchious app's preview target: dotnet run -f net10.0 [-- --urls=... --no-browser
    /// --session-seconds=...], -- --inspector for the live inspector of the app running on a watch, or -- --live for live mode.
    /// </remarks>
    /// <param name="createApp">Creates the app, for each page load anew.</param>
    /// <param name="args">The arguments of the command line.</param>
    /// <param name="cancellationToken">Ends it, as Ctrl+C does.</param>
    /// <returns>A task that ends with it.</returns>
    public static async Task RunAsync(Func<WatchiousApp> createApp, string[] args, CancellationToken cancellationToken = default)
    {
        var url = FindArgument(args, UrlsArgument);
        var runtimeSessionDuration = ParseSeconds(FindArgument(args, SessionSecondsArgument));
        var openBrowser = !args.Contains("--no-browser");
        if (args.Contains("--live"))
        {
            var liveOptions = new WatchiousLiveOptions { OpenBrowser = openBrowser, RuntimeSessionDuration = runtimeSessionDuration };
            liveOptions.Url = url ?? liveOptions.Url;
            await WatchiousLive.RunAsync(createApp, liveOptions, cancellationToken);
            return;
        }

        if (args.Contains("--inspector"))
        {
            var inspectorOptions = new WatchiousInspectorOptions { OpenBrowser = openBrowser };
            inspectorOptions.Url = url ?? inspectorOptions.Url;
            await WatchiousInspector.RunAsync(inspectorOptions, cancellationToken);
            return;
        }

        var options = new WatchiousPreviewOptions { OpenBrowser = openBrowser, RuntimeSessionDuration = runtimeSessionDuration };
        options.Url = url ?? options.Url;
        await RunAsync(createApp, options, cancellationToken);
    }

    /// <summary>Runs the preview.</summary>
    /// <param name="createApp">Creates the app, for each page load anew.</param>
    /// <param name="options">How the preview runs.</param>
    /// <param name="cancellationToken">Ends it, as Ctrl+C does.</param>
    /// <returns>A task that ends with it.</returns>
    public static async Task RunAsync(Func<WatchiousApp> createApp, WatchiousPreviewOptions options, CancellationToken cancellationToken = default)
    {
        await using var server = Start(createApp, options);
        await server.StartAsync(cancellationToken);
        Console.WriteLine($"Watchious preview: {options.Url}");
        var isPageOpen = await RunningCode.IsPageOpenAsync(cancellationToken);
        if (options.OpenBrowser && !isPageOpen)
        {
            ComputerBrowser.Open(options.Url);
        }

        await server.WaitForShutdownAsync(cancellationToken);
    }

    internal static WebApplication Start(Func<WatchiousApp> createApp, WatchiousPreviewOptions options)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls(options.Url);
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        var web = builder.Build();
        web.UseLocalOnlyRequests();
        web.UseWebSockets();

        var notificationSchedule = PreviewWatch.NewSchedule();
        web.MapGet("/", () => Results.Content(PageResources.ReadWithSimulation("index.html", options.SimulationDirectory), "text/html"));
        web.MapGet("/watches", () => Results.Content(PageResources.Read("watches.html"), "text/html"));
        web.MapPageResources("icons.js", "glance.js", "map.js", "simulation.js", "preview.js", "watches.js", "preview.css", PageResources.IconFont);
        web.MapRunningCode();
        web.MapGet("/images/{name}", (string name) => PreviewImages.Find(options.ImagesDirectory, name));
        web.MapGet("/fonts/{name}", (string name) => PreviewFonts.Find(options.FontsDirectory, name));
        web.Map("/session", async context =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            // Stopping the server ends the sessions; on its own it would wait for each page to close them.
            var lifetime = context.RequestServices.GetRequiredService<IHostApplicationLifetime>();
            using var stopping = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, lifetime.ApplicationStopping);
            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            var watch = PreviewWatch.Parse(
                context.Request.Query, notificationSchedule, options.SimulationDirectory, ComputerBrowser.Create(options.OpenBrowser));
            await new PreviewSession(socket, createApp, watch, options.RuntimeSessionDuration, context.Request.Query["route"]).RunAsync(stopping.Token);
        });
        return web;
    }

    private static string? FindArgument(string[] args, string name)
    {
        return args.FirstOrDefault(argument => argument.StartsWith(name, StringComparison.Ordinal))?[name.Length..];
    }

    private static TimeSpan? ParseSeconds(string? text)
    {
        if (text is null)
        {
            return null;
        }

        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) && seconds > 0
            ? TimeSpan.FromSeconds(seconds)
            : throw new ArgumentException($"{SessionSecondsArgument}{text} isn't a number of seconds.");
    }
}

internal static class ComputerBrowser
{
    public static void Open(string url)
    {
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    // With --no-browser the log still has the page's address.
    public static Action<Uri> Create(bool isOpening)
    {
        return isOpening ? page => Open(page.AbsoluteUri) : _ => { };
    }
}

internal static class PageResources
{
    public const string IconFont = "material-icons-round.woff2";

    // What the pages load, under the same names.
    public static void MapPageResources(this IEndpointRouteBuilder web, params string[] names)
    {
        foreach (var name in names)
        {
            var contentType = Path.GetExtension(name) switch
            {
                ".js" => "text/javascript; charset=utf-8",
                ".css" => "text/css; charset=utf-8",
                ".woff2" => "font/woff2",
                var extension => throw new ArgumentException($"The preview has no content type for {extension} files.", nameof(names)),
            };
            web.MapGet("/" + name, () => Results.Stream(Open(name), contentType));
        }
    }

    public static string Read(string name)
    {
        using var reader = new StreamReader(Open(name));
        return reader.ReadToEnd();
    }

    // The preview's and live mode's page have the same controls.
    public static string ReadWithSimulation(string name, string simulationDirectory)
    {
        return Read(name)
            .Replace("<!-- simulation.html -->", Read("simulation.html"), StringComparison.Ordinal)
            .Replace("<!-- routes -->", new PreviewRoutes(simulationDirectory).ToOptions(), StringComparison.Ordinal);
    }

    private static Stream Open(string name)
    {
        return typeof(PageResources).Assembly.GetManifestResourceStream("wwwroot/" + name)
            ?? throw new InvalidOperationException($"The preview page resource {name} is missing.");
    }
}
