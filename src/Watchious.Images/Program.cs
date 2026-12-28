using System.Globalization;
using Watchious.Images;
using Watchious.Tools;

// dotnet Watchious.Images.dll icon|images|tiles <settings file>: draws the app's icon, its images, or its Tiles for the watch's list, as the
// settings file (key=value lines, written by Watchious.Sdk.AppIcon.targets, Watchious.Sdk.Images.targets and
// Kebechet.Watchious.Glance.targets) describes. A file and not arguments, so that colors (#), sizes (%) and paths reach it unchanged through
// cmd.exe and sh alike. A problem is printed in MSBuild's error format, which the build shows as an error of the app's project.
const string ToolName = "Watchious.Images";
var command = args.Length == 2 ? args[0] : "";
var (code, item) = command switch
{
    "icon" => ("WATCHIOUS006", "WatchiousAppIcon"),
    "images" => ("WATCHIOUS031", "WatchiousImage"),
    "tiles" => ("WATCHIOUS041", "WatchiousGlanceCard"),
    _ => ("", ""),
};
if (code.Length == 0)
{
    Console.WriteLine($"{ToolName} : error : give icon, images or tiles, and the settings file.");
    return 1;
}

string? origin = null;
try
{
    var settingsFile = SettingsFile.Read(args[1]);
    origin = settingsFile.Get("origin");
    var output = settingsFile.Get("output") ?? throw new ImageException("the settings file names no output folder.");
    var platform = settingsFile.Get("platform");
    switch (command)
    {
        case "icon":
            DrawIcon(settingsFile, platform, output);
            break;
        case "images":
            DrawImages(settingsFile, platform, output);
            break;
        default:
            DrawTiles(settingsFile, output);
            break;
    }

    return 0;
}
catch (ImageException exception)
{
    Console.WriteLine($"{origin ?? ToolName} : error {code} : {item}: {exception.Message}");
    return 1;
}
catch (Exception exception)
{
    Console.WriteLine($"{origin ?? ToolName} : error {code} : {item}: it couldn't be drawn: {exception.GetType().Name}: {exception.Message}");
    return 1;
}

void DrawIcon(SettingsFile settingsFile, string? platform, string output)
{
    var foreground = settingsFile.Get("foreground");
    var notificationIcon = settingsFile.Get("notification-icon");
    if (platform == "wearos")
    {
        var shape = notificationIcon ?? foreground;
        if (shape is not null && !AppIconRenderer.HasShape(shape))
        {
            Warn("WATCHIOUS027", $"'{shape}' has no transparent part. Wear OS draws the icon of a notification in one color, so there it is a full rectangle. Give the app a picture with a transparent background for it: <WatchiousNotificationIcon Include=\"Resources/AppIcon/notification.svg\" />.");
        }

        if (foreground is null && notificationIcon is not null)
        {
            AppIconRenderer.WriteWearOSNotificationIcon(notificationIcon, output);
            return;
        }
    }

    if (foreground is null)
    {
        throw new ImageException("the item has no Include, the picture.");
    }

    var settings = ReadIcon(settingsFile, foreground);
    switch (platform)
    {
        case "watchos":
            AppIconRenderer.WriteWatchOS(settings, output);
            break;
        case "wearos":
            AppIconRenderer.WriteWearOS(settings, output, notificationIcon);
            break;
        default:
            throw new ImageException($"'{platform}' isn't a platform: use watchos or wearos.");
    }
}

AppIconSettings ReadIcon(SettingsFile settingsFile, string foreground)
{
    var size = settingsFile.Get("foreground-size");
    var tint = settingsFile.Get("foreground-tint-color");
    var backgroundColor = settingsFile.Get("background-color");
    return new AppIconSettings(
        foreground,
        size is null ? AppIconSettings.DefaultForegroundSize : AppIconSettings.ParseSize(size),
        tint is null ? null : AppIconSettings.ParseColor(tint, "ForegroundTintColor"),
        backgroundColor is null ? AppIconSettings.DefaultBackgroundColor : AppIconSettings.ParseColor(backgroundColor, "BackgroundColor"),
        settingsFile.Get("background-file"));
}

void DrawTiles(SettingsFile settingsFile, string output)
{
    var iconFile = settingsFile.Get("icon-settings");
    var icon = iconFile is null ? null : SettingsFile.Read(iconFile);
    var foreground = icon?.Get("foreground");
    var appIcon = foreground is null ? null : ReadIcon(icon!, foreground);
    var images = settingsFile.GetAll("image").ToList();
    foreach (var line in File.ReadAllLines(settingsFile.Get("tiles")!))
    {
        var picture = TilePicture.Parse(line);
        var image = picture.Image is null ? null : images.FirstOrDefault(path => Path.GetFileNameWithoutExtension(path) == picture.Image);
        if (picture.Image is not null && image is null)
        {
            throw new ImageException($"the Image '{picture.Image}' isn't one of the app's images in Resources/Images.");
        }

        if (!TilePictureRenderer.CanDraw(picture.Title + picture.Text))
        {
            Warn("WATCHIOUS042", $"The picture for the watch's list of Tiles, {picture.File}, can't have its texts: the build has only Latin, Greek and Cyrillic letters. {(picture.IsNeutral ? "It is drawn without them" : "The list shows the one of the app's own language instead")}. Give the card a picture of your own, 400 x 400 pixels, among the app's images: <WatchiousGlanceCard ... PreviewImage=\"my_tile\" />.");
            if (!picture.IsNeutral)
            {
                continue;
            }

            picture = picture with { Title = "", Text = null };
        }

        TilePictureRenderer.Write(picture, appIcon, icon?.Get("notification-icon"), image, Path.Combine(output, picture.File));
    }
}

void DrawImages(SettingsFile settingsFile, string? platform, string output)
{
    Action<AppImage, string> write = platform switch
    {
        "watchos" => AppImageRenderer.WriteWatchOS,
        "wearos" => AppImageRenderer.WriteWearOS,
        "preview" => AppImageRenderer.WritePreview,
        _ => throw new ImageException($"'{platform}' isn't a platform: use watchos, wearos or preview."),
    };
    // The BaseSize, a | and the path.
    var images = settingsFile.GetAll("image").Select(line =>
    {
        var separator = line.IndexOf('|');
        var baseSize = line[..separator];
        return new AppImage(line[(separator + 1)..], string.IsNullOrWhiteSpace(baseSize) ? null : AppImage.ParseBaseSize(baseSize));
    }).ToList();

    var sameName = images.GroupBy(image => image.Name).FirstOrDefault(group => group.Count() > 1);
    if (sameName is not null)
    {
        throw new ImageException($"more than one is named '{sameName.Key}': {string.Join(", ", sameName.Select(image => image.Path))}. The SDK already takes the ones in Resources/Images, so a setting for one of them is an Update and not an Include: <WatchiousImage Update=\"Resources/Images/{Path.GetFileName(sameName.First().Path)}\" BaseSize=\"40,40\" />.");
    }

    foreach (var image in images)
    {
        try
        {
            DrawImage(image, write, output);
        }
        catch (Exception exception) when (exception is not ImageException)
        {
            throw new ImageException($"'{image.Path}' couldn't be drawn: {exception.GetType().Name}: {exception.Message}");
        }
    }
}

void DrawImage(AppImage image, Action<AppImage, string> write, string output)
{
    var size = AppImageRenderer.GetShownSize(image);
    if (AppImageRenderer.IsFarLargerThanAScreen(size))
    {
        var megabytes = AppImageRenderer.GetLargestMemory(size) / 1024 / 1024;
        Warn("WATCHIOUS030", string.Create(CultureInfo.InvariantCulture, $"'{image.Path}' is {size.Width:0} x {size.Height:0}, far larger than any watch's screen, whose longest side is {AppImageRenderer.LongestScreenSide} at most. While it is shown it can take {megabytes} MB of the watch's memory. Give it the size it is shown at, and the build makes a small one for each watch: <WatchiousImage Update=\"Resources/Images/{Path.GetFileName(image.Path)}\" BaseSize=\"200,200\" />."));
    }

    if (image.IsDrawn)
    {
        write(image, output);
    }
}

void Warn(string warningCode, string text) => Console.WriteLine($"{origin ?? ToolName} : warning {warningCode} : {text}");
