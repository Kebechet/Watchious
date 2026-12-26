using System.Net;
using System.Xml;
using Microsoft.Extensions.Logging;

namespace Watchious.Preview;

// The GPX files in the app project's Simulation folder, which Watchious.Sdk copies next to the preview.
internal sealed class PreviewRoutes(string? directory)
{
    private const string BuiltInName = "Built-in";

    public static PreviewRoutes None { get; } = new(null);

    // Without the file extension.
    private List<string> Names => directory is null || !Directory.Exists(directory)
        ? []
        : [.. Directory.EnumerateFiles(directory, "*.gpx").Select(file => Path.GetFileNameWithoutExtension(file)).Order(StringComparer.OrdinalIgnoreCase)];

    // The app's first route when it has none of that name, and the built-in one when it has none at all.
    public PreviewRoute Load(string name, ILogger logger)
    {
        var names = Names;
        var chosen = names.Find(candidate => candidate == name) ?? names.FirstOrDefault();
        if (chosen is null || name == BuiltInName)
        {
            return PreviewRoute.BuiltIn;
        }

        var path = Path.Combine(directory!, chosen + ".gpx");
        try
        {
            using var file = File.OpenRead(path);
            return PreviewRoute.Read(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or XmlException or FormatException)
        {
            logger.LogWarning("The route {Path} can't be read, so the watch follows the built-in one: {Problem}", path, exception.Message);
            return PreviewRoute.BuiltIn;
        }
    }

    // For the page's list. The first one, which the watch follows until another is picked, has no value.
    public string ToOptions()
    {
        return string.Join('\n', Names.Append(BuiltInName).Select((name, index) =>
        {
            var text = WebUtility.HtmlEncode(name);
            return index == 0 ? $"<option value=\"\" selected>{text}</option>" : $"<option value=\"{text}\">{text}</option>";
        }));
    }
}
