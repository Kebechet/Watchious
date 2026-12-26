using System.Xml.Linq;
using Microsoft.AspNetCore.Http;

namespace Watchious.Preview;

// The app's images, which the build puts next to the program (Watchious.Sdk.Images.targets).
internal static class PreviewImages
{
    // Of the picture, in dp.
    internal const string WidthHeader = "Watchious-Width";

    private static readonly (string Extension, string ContentType)[] _types = [(".svg", "image/svg+xml"), (".png", "image/png"), (".jpg", "image/jpeg")];

    public static IResult Find(string directory, string name)
    {
        var file = FindFile(directory, name);
        return file is null ? Results.NotFound() : Results.File(file.Value.Path, file.Value.ContentType);
    }

    public static string[] List(string directory)
    {
        var files = Directory.Exists(directory) ? Directory.GetFiles(directory) : [];
        return [.. files.Select(file => Path.GetFileNameWithoutExtension(file)!).Distinct().Where(name => FindFile(directory, name) is not null)];
    }

    // For the Wear OS live host, as Android can't draw an SVG: the picture inside it, and the width that it is shown at.
    public static IResult FindPicture(string directory, string name, HttpResponse response)
    {
        var file = FindFile(directory, name);
        if (file is null || Path.GetExtension(file.Value.Path) != ".svg")
        {
            return Find(directory, name);
        }

        const string encoding = ";base64,";
        var svg = XElement.Load(file.Value.Path);
        var width = svg.Attribute("width")?.Value;
        var picture = svg.Elements().Select(element => element.Attribute("href")?.Value).FirstOrDefault(address => address is not null);
        var start = picture?.IndexOf(encoding, StringComparison.Ordinal) ?? -1;
        if (picture is null || start < 0)
        {
            return Results.NotFound();
        }

        response.Headers[WidthHeader] = width;
        return Results.Bytes(Convert.FromBase64String(picture[(start + encoding.Length)..]), picture["data:".Length..start]);
    }

    // Image names are restricted to letters, digits and _ (Watchious.Sdk checks them), so a name can't leave the folder.
    private static (string Path, string ContentType)? FindFile(string directory, string name)
    {
        if (!name.All(character => char.IsAsciiLetterOrDigit(character) || character == '_'))
        {
            return null;
        }

        // The build draws an SVG, and an image with a BaseSize, into an SVG (AppImageRenderer.WritePreview).
        foreach (var (extension, contentType) in _types)
        {
            var path = Path.Combine(directory, name + extension);
            if (File.Exists(path))
            {
                return (path, contentType);
            }
        }

        return null;
    }
}
