using System.Text.RegularExpressions;
using HarfBuzzSharp;
using SkiaSharp;

namespace Watchious.Images;

// The icons of Google's Material Icons Round font. The app names them as Watchious's Icon or as Compose does; icons.js of the preview has the
// same names, and MaterialIconFontTests compares both.
public static partial class MaterialIconFont
{
    private const string FileName = "MaterialIconsRound-Regular.otf";

    private static readonly Dictionary<string, string> SharedIcons = new()
    {
        ["Heart"] = "favorite", ["Star"] = "star", ["Bell"] = "notifications", ["Home"] = "home", ["Person"] = "person",
        ["Settings"] = "settings", ["Info"] = "info", ["Warning"] = "warning", ["Search"] = "search", ["Lock"] = "lock", ["Plus"] = "add",
        ["Minus"] = "remove", ["Checkmark"] = "check", ["Close"] = "close", ["Edit"] = "edit", ["Delete"] = "delete", ["Refresh"] = "refresh",
        ["Share"] = "share", ["ChevronLeft"] = "chevron_left", ["ChevronRight"] = "chevron_right", ["ChevronUp"] = "keyboard_arrow_up",
        ["ChevronDown"] = "keyboard_arrow_down", ["ChevronBackward"] = "keyboard_arrow_left", ["ChevronForward"] = "keyboard_arrow_right",
        ["Play"] = "play_arrow", ["Pause"] = "pause", ["Stop"] = "stop", ["Microphone"] = "mic", ["Speaker"] = "volume_up",
        ["Music"] = "music_note", ["Phone"] = "call", ["Message"] = "chat", ["Location"] = "location_on", ["Calendar"] = "calendar_today",
        ["Clock"] = "schedule", ["Timer"] = "timer", ["Alarm"] = "alarm", ["Run"] = "directions_run", ["Walk"] = "directions_walk",
        ["Bike"] = "directions_bike", ["Swim"] = "pool", ["Dumbbell"] = "fitness_center", ["Flame"] = "local_fire_department",
        ["Bolt"] = "bolt", ["Drop"] = "water_drop", ["Moon"] = "bedtime", ["Sun"] = "wb_sunny", ["Battery"] = "battery_full",
        ["Wifi"] = "wifi", ["List"] = "list",
    };

    private static readonly Dictionary<string, string> OddNames = new()
    {
        ["Co2"] = "co2", ["Crop169"] = "crop_16_9", ["Crop32"] = "crop_3_2", ["Crop54"] = "crop_5_4", ["Crop75"] = "crop_7_5",
        ["Grid3x3"] = "grid_3x3", ["Grid4x4"] = "grid_4x4", ["StarBorderPurple500"] = "star_border_purple500",
        ["StarPurple500"] = "star_purple500",
    };

    public static string? NameOf(string? icon, string? materialIcon)
    {
        if (materialIcon is not null)
        {
            return OddNames.GetValueOrDefault(materialIcon) ?? SplitWords(materialIcon);
        }

        return icon is null ? null : SharedIcons.GetValueOrDefault(icon);
    }

    // As large as the box, or null when the font doesn't have it.
    public static SKPath? CreatePath(string name, SKRect box)
    {
        // The font has a ligature for each icon: its name, written out.
        var bytes = EmbeddedFont.Read(FileName);
        using var stream = new MemoryStream(bytes);
        using var blob = Blob.FromStream(stream);
        using var face = new Face(blob, 0);
        using var font = new Font(face);
        using var text = new HarfBuzzSharp.Buffer();
        text.AddUtf8(name);
        text.GuessSegmentProperties();
        font.Shape(text);
        if (text.Length != 1 || text.GlyphInfos[0].Codepoint == 0)
        {
            return null;
        }

        using var typeface = EmbeddedFont.Load(FileName);
        using var skiaFont = new SKFont(typeface, box.Width);
        var path = skiaFont.GetGlyphPath((ushort)text.GlyphInfos[0].Codepoint);
        // An icon stands on the line, in a square as large as the font.
        path.Transform(SKMatrix.CreateTranslation(box.Left, box.Bottom));
        return path;
    }

    // DirectionsRun as directions_run, Battery5Bar as battery_5_bar, AddAPhoto as add_a_photo, and _3dRotation as 3d_rotation.
    private static string SplitWords(string composeName)
    {
        var words = BeforeUpperOrDigit().Replace(composeName, "$1_$2");
        return AfterUpperOrDigit().Replace(words, "$1_$2").TrimStart('_').ToLowerInvariant();
    }

    [GeneratedRegex("([a-z])([A-Z0-9])")]
    private static partial Regex BeforeUpperOrDigit();

    [GeneratedRegex("([0-9A-Z])([A-Z])")]
    private static partial Regex AfterUpperOrDigit();
}
