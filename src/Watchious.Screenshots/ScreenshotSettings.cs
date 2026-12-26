using Watchious.Tools;

namespace Watchious.Screenshots;

/// <param name="Route">"/" is the app's first page.</param>
public sealed record ScreenshotPage(string Name, string Route)
{
    public const string FirstPage = "/";

    /// <summary>The file's name when the project gives none: goal-Steps for /goal/Steps.</summary>
    public static string NameOf(string route)
    {
        var name = string.Concat(route.Trim('/').Select(character => char.IsLetterOrDigit(character) || character is '-' or '_' ? character : '-'));
        return name.Length == 0 ? "start" : name;
    }
}

/// <summary>What the app's project says, written by Watchious.Sdk.Screenshots.targets.</summary>
public sealed record ScreenshotSettings
{
    public required string Project { get; init; }

    /// <summary>Or watchOS.</summary>
    public required bool IsWearOS { get; init; }

    /// <summary>The package name on Wear OS, the bundle identifier on watchOS.</summary>
    public required string App { get; init; }

    /// <summary>The built watch app, which goes into the simulator.</summary>
    public string? AppBundle { get; init; }

    public Version MinimumWatchOSVersion { get; init; } = new(0, 0);

    /// <summary>adb's serial of the Wear OS watch, or the name or UDID of the watchOS simulator.</summary>
    public string? Watch { get; init; }

    public string? AndroidSdkDirectory { get; init; }

    public required string Output { get; init; }

    /// <summary>Empty for the watch's own language.</summary>
    public IReadOnlyList<string> Languages { get; init; } = [];

    public required IReadOnlyList<ScreenshotPage> Pages { get; init; }

    /// <summary>The troubleshooting page, up to the number of a diagnostic.</summary>
    public string HelpLink { get; init; } = string.Empty;

    public static ScreenshotSettings Read(string path)
    {
        var file = SettingsFile.Read(path);
        return new ScreenshotSettings
        {
            Project = file.Get("project")!,
            IsWearOS = file.Get("platform") == "wearos",
            App = file.Get("app")!,
            AppBundle = file.Get("app-bundle"),
            MinimumWatchOSVersion = Version.Parse(file.Get("minimum-watchos") ?? "0.0"),
            Watch = file.Get("watch"),
            AndroidSdkDirectory = file.Get("android-sdk"),
            Output = file.Get("output")!,
            Languages = file.GetAll("language").ToList(),
            Pages = file.GetAll("page").Select(ReadPage).ToList(),
            HelpLink = file.Get("help-link") ?? string.Empty,
        };
    }

    // The name, which can be empty, a | and the route.
    private static ScreenshotPage ReadPage(string line)
    {
        var separator = line.IndexOf('|');
        var (name, route) = (line[..separator].Trim(), line[(separator + 1)..].Trim());
        return new ScreenshotPage(name.Length > 0 ? name : ScreenshotPage.NameOf(route), route);
    }
}
