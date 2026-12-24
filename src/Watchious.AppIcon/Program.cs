using Watchious.AppIcon;
using Watchious.Tools;

// dotnet Watchious.AppIcon.dll <settings file>: draws the icon that the settings file (key=value lines, written by
// Watchious.Sdk.AppIcon.targets) describes. A file and not arguments, so that colors (#), sizes (%) and paths reach it
// unchanged through cmd.exe and sh alike. A problem is printed in MSBuild's error format, which the build shows as an
// error of the app's project.
string? origin = null;
try
{
    if (args.Length != 1)
    {
        throw new AppIconException("give the settings file, and only it.");
    }

    var settingsFile = SettingsFile.Read(args[0]);
    origin = settingsFile.Get("origin");
    var output = settingsFile.Get("output") ?? throw new AppIconException("the settings file names no output folder.");
    var platform = settingsFile.Get("platform");
    var foreground = settingsFile.Get("foreground");
    var notificationIcon = settingsFile.Get("notification-icon");
    if (platform == "wearos")
    {
        var shape = notificationIcon ?? foreground;
        if (shape is not null && !AppIconRenderer.HasShape(shape))
        {
            Console.WriteLine($"{origin ?? "Watchious.AppIcon"} : warning WATCHIOUS027 : '{shape}' has no transparent part. Wear OS draws the icon of a notification in one color, so there it is a full rectangle. Give the app a picture with a transparent background for it: <WatchiousNotificationIcon Include=\"Resources/AppIcon/notification.svg\" />.");
        }

        if (foreground is null && notificationIcon is not null)
        {
            AppIconRenderer.WriteWearOSNotificationIcon(notificationIcon, output);
            return 0;
        }
    }

    if (foreground is null)
    {
        throw new AppIconException("the item has no Include, the picture.");
    }

    var size = settingsFile.Get("foreground-size");
    var tint = settingsFile.Get("foreground-tint-color");
    var backgroundColor = settingsFile.Get("background-color");
    var settings = new AppIconSettings(
        foreground,
        size is null ? AppIconSettings.DefaultForegroundSize : AppIconSettings.ParseSize(size),
        tint is null ? null : AppIconSettings.ParseColor(tint, "ForegroundTintColor"),
        backgroundColor is null ? AppIconSettings.DefaultBackgroundColor : AppIconSettings.ParseColor(backgroundColor, "BackgroundColor"),
        settingsFile.Get("background-file"));

    switch (platform)
    {
        case "watchos":
            AppIconRenderer.WriteWatchOS(settings, output);
            break;
        case "wearos":
            AppIconRenderer.WriteWearOS(settings, output, notificationIcon);
            break;
        default:
            throw new AppIconException($"'{platform}' isn't a platform: use watchos or wearos.");
    }

    return 0;
}
catch (AppIconException exception)
{
    Console.WriteLine($"{origin ?? "Watchious.AppIcon"} : error WATCHIOUS006 : WatchiousAppIcon: {exception.Message}");
    return 1;
}
catch (Exception exception)
{
    Console.WriteLine($"{origin ?? "Watchious.AppIcon"} : error WATCHIOUS006 : WatchiousAppIcon: the icon couldn't be drawn: {exception.GetType().Name}: {exception.Message}");
    return 1;
}
