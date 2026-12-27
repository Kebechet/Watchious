namespace Watchious.Hosting;

/// <summary>The app's own fonts, under MAUI's names (WatchiousAppBuilder.ConfigureFonts).</summary>
public sealed class FontCollection
{
    private static readonly string[] Extensions = [".ttf", ".otf"];

    // The files, by the names that a FontFamily can have.
    private readonly SortedDictionary<string, string> _files = new(StringComparer.Ordinal);

    internal FontCollection()
    {
    }

    /// <summary>Adds a font of the app's Resources/Fonts.</summary>
    /// <param name="fileName">The name of its file, such as "Inter-Regular.ttf".</param>
    /// <param name="alias">
    /// The name that a FontFamily has for it, such as "Inter". The file's name without its extension works too.
    /// </param>
    /// <returns>The same collection.</returns>
    /// <exception cref="ArgumentException">fileName isn't the name of a .ttf or .otf file, or a name has a "=" or a line break.</exception>
    public FontCollection AddFont(string fileName, string? alias = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        if (!Extensions.Contains(Path.GetExtension(fileName), StringComparer.OrdinalIgnoreCase) || fileName.AsSpan().ContainsAny('/', '\\'))
        {
            throw new ArgumentException($"\"{fileName}\" must be the name of a .ttf or .otf file in Resources/Fonts, without a folder.", nameof(fileName));
        }

        // They separate the names on their way to the watch.
        if ((fileName + alias).AsSpan().ContainsAny('=', '\n'))
        {
            throw new ArgumentException($"The font \"{alias ?? fileName}\" can't have a \"=\" or a line break in its names.", nameof(alias));
        }

        _files[Path.GetFileNameWithoutExtension(fileName)] = fileName;
        if (!string.IsNullOrWhiteSpace(alias))
        {
            _files[alias] = fileName;
        }

        return this;
    }

    // "Inter=Inter-Regular.ttf", a line for each name.
    internal string? ToProtocol()
    {
        return _files.Count == 0 ? null : string.Join('\n', _files.Select(font => $"{font.Key}={font.Value}"));
    }
}
