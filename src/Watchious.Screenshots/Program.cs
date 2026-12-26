using Watchious.Screenshots;
using Watchious.Testing;

// dotnet Watchious.Screenshots.dll <settings file>: opens the pages that the settings file (key=value lines, written by
// Watchious.Sdk.Screenshots.targets) names on the watch, and saves a picture of each. A problem is printed in MSBuild's
// format, which the build shows as an error or a warning of the app's project.
var settings = ScreenshotSettings.Read(args[0]);
try
{
    await TakeAsync();
    return 0;
}
catch (Exception exception)
{
    Console.WriteLine($"{settings.Project} : error WATCHIOUS033: Watchious: {OnOneLine(exception.Message)} ({settings.HelpLink}033)");
    return 1;
}

async Task TakeAsync()
{
    WatchSimulator? simulator = null;
    if (!settings.IsWearOS)
    {
        simulator = await WatchSimulator.PrepareAsync(settings);
        Console.WriteLine($"Watchious: taking the pictures on {simulator.Name}, watchOS {simulator.Version}");
    }

    var hasWarned = false;
    foreach (var language in settings.Languages.DefaultIfEmpty(null))
    {
        foreach (var page in settings.Pages)
        {
            var file = Path.Combine(settings.Output, language ?? string.Empty, $"{page.Name}.png");
            var screenshot = await TakePageAsync(CreateApp(simulator, language), page, file);
            Console.WriteLine($"  {page.Route} -> {file} ({screenshot.Width}x{screenshot.Height})");
            var problem = StoreRules.FindProblem(settings.IsWearOS, screenshot.Width, screenshot.Height);
            if (problem is not null && !hasWarned)
            {
                hasWarned = true;
                Console.WriteLine($"{settings.Project} : warning WATCHIOUS033: Watchious: {problem} ({settings.HelpLink}033)");
            }
        }
    }
}

RemoteApp CreateApp(WatchSimulator? simulator, string? language)
{
    return settings.IsWearOS
        ? new WearOSApp(settings.App) { Serial = settings.Watch, AndroidSdkDirectory = settings.AndroidSdkDirectory, Language = language }
        : new WatchOSApp(settings.App) { Simulator = simulator!.Id, Language = language };
}

// The app starts anew for each page, so that none of them depends on what another one did.
async Task<Screenshot> TakePageAsync(RemoteApp app, ScreenshotPage page, string file)
{
    try
    {
        var options = new RemoteWatchOptions { Route = page.Route == ScreenshotPage.FirstPage ? null : page.Route, StartTimeout = TimeSpan.FromMinutes(2) };
        await using var watch = await RemoteWatch.StartAsync(app, options);
        return await watch.SaveScreenshotAsync(file, CancellationToken.None);
    }
    catch (Exception exception)
    {
        throw new InvalidOperationException($"there is no picture of {page.Route}: {exception.Message}", exception);
    }
}

static string OnOneLine(string text)
{
    return string.Join(' ', text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
}
