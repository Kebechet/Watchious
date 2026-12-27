using Microsoft.AspNetCore.Http;

namespace Watchious.Preview;

// The app's fonts by the names of their files, which the build puts next to the program (Watchious.Sdk.Assets.targets).
internal static class PreviewFonts
{
    public static IResult Find(string directory, string name)
    {
        // Compared with the files there are, so that a name can't leave the folder.
        return List(directory).Contains(name)
            ? Results.File(Path.Combine(directory, name), Path.GetExtension(name).Equals(".otf", StringComparison.OrdinalIgnoreCase) ? "font/otf" : "font/ttf")
            : Results.NotFound();
    }

    public static string[] List(string directory)
    {
        return Directory.Exists(directory) ? [.. Directory.GetFiles(directory).Select(file => Path.GetFileName(file))] : [];
    }
}
