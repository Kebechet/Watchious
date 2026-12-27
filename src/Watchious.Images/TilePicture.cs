using System.Globalization;

namespace Watchious.Images;

// What a WatchiousGlanceCard shows in the watch's list of Tiles, in one language.
public sealed record TilePicture(string File, string Title)
{
    public string? Text { get; init; }

    // From 0 to 1, for the ring.
    public double? Value { get; init; }

    public string? Icon { get; init; }

    public string? MaterialIcon { get; init; }

    // One of the app's images, by its name.
    public string? Image { get; init; }

    // Android's folder for every language without a picture of its own.
    public bool IsNeutral => File.StartsWith("drawable-nodpi/", StringComparison.Ordinal);

    // A line of the file that the Watchious.Doctor tool writes (WearOSGlanceFiles.cs).
    public static TilePicture Parse(string line)
    {
        var fields = line.Split('\t');
        var value = Field(3);
        return new TilePicture(fields[0], fields[1])
        {
            Text = Field(2),
            Value = value is null ? null : double.Parse(value, CultureInfo.InvariantCulture),
            Icon = Field(4),
            MaterialIcon = Field(5),
            Image = Field(6),
        };

        string? Field(int index)
        {
            return index < fields.Length && fields[index].Length > 0 ? fields[index] : null;
        }
    }
}
