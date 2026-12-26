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

public sealed class WatchiousPreviewOptions
{
    public string Url { get; set; } = "http://localhost:5290";

    public bool OpenBrowser { get; set; } = true;

    // The app's images (Resources/Images); Watchious.Sdk copies them next to the preview.
    public string ImagesDirectory { get; set; } = Path.Combine(AppContext.BaseDirectory, "Resources", "Images");

    // The routes that the simulated watch's user can follow (*.gpx) and what its phone answers (phone.json), in the app project's
    // folder of the same name; Watchious.Sdk copies it next to the preview.
    public string SimulationDirectory { get; set; } = Path.Combine(AppContext.BaseDirectory, "Simulation");

    // Ends the app's IRuntimeSession this long after its start, to try Expiring and Ended without waiting. Null: as on a watch.
    public TimeSpan? RuntimeSessionDuration { get; set; }
}

// Runs a Watchious app on the desktop: a local page renders it in a watch frame from the same patches the watch hosts
// get, and sends taps back as events. Each page load starts a new instance of the app. The app runs in this
// process, so a .NET debugger stops in its pages and services.
public static class WatchiousPreview
{
    private const string UrlsArgument = "--urls=";
    private const string SessionSecondsArgument = "--session-seconds=";

    // The generated Main of a Watchious app's preview target:
    // dotnet run -f net10.0 [-- --urls=... --no-browser --session-seconds=...],
    // -- --inspector for the live inspector of the app running on a watch, or -- --live for live mode.
    public static async Task RunAsync(Func<WatchiousApp> createApp, string[] args, CancellationToken cancellationToken = default)
    {
        var url = FindArgument(args, UrlsArgument);
        var runtimeSessionDuration = ParseSeconds(FindArgument(args, SessionSecondsArgument));
        var openBrowser = !args.Contains("--no-browser");
        if (args.Contains("--live"))
        {
            var liveOptions = new WatchiousLiveOptions { RuntimeSessionDuration = runtimeSessionDuration };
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

    public static async Task RunAsync(Func<WatchiousApp> createApp, WatchiousPreviewOptions options, CancellationToken cancellationToken = default)
    {
        await using var server = Start(createApp, options);
        await server.StartAsync(cancellationToken);
        Console.WriteLine($"Watchious preview: {options.Url}");
        if (options.OpenBrowser)
        {
            Process.Start(new ProcessStartInfo(options.Url) { UseShellExecute = true });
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
        web.MapPageResources("simulation.js", "preview.js", "watches.js", "preview.css", PageResources.IconFont);
        web.MapGet("/images/{name}", (string name) => PreviewImages.Find(options.ImagesDirectory, name));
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
            var watch = PreviewWatch.Parse(context.Request.Query, notificationSchedule, options.SimulationDirectory);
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

internal static class PreviewImages
{
    // Image names are restricted to letters, digits and _ (Watchious.Sdk checks them), so a name can't leave the
    // folder.
    public static IResult Find(string directory, string name)
    {
        if (!name.All(character => char.IsAsciiLetterOrDigit(character) || character == '_'))
        {
            return Results.NotFound();
        }

        // The build draws an SVG, and an image with a BaseSize, into an SVG (AppImageRenderer.WritePreview).
        foreach (var (extension, contentType) in new[] { (".svg", "image/svg+xml"), (".png", "image/png"), (".jpg", "image/jpeg") })
        {
            var path = Path.Combine(directory, name + extension);
            if (File.Exists(path))
            {
                return Results.File(path, contentType);
            }
        }

        return Results.NotFound();
    }
}
