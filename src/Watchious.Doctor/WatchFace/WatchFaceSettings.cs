using System.Globalization;
using Watchious.Doctor.Glance;
using Watchious.Tools;

namespace Watchious.Doctor.WatchFace;

/// <summary>The app's watch face and the tools that build it (Kebechet.Watchious.Glance.WatchFace.targets).</summary>
public sealed record WatchFaceSettings
{
    public required string Project { get; init; }

    public required string HelpLink { get; init; }

    /// <summary>The app's folder with the face, in the layout of Android's resources: raw/watchface.xml, drawable/preview.png.</summary>
    public required string Folder { get; init; }

    /// <summary>The folder for the files, which has no others.</summary>
    public required string Output { get; init; }

    public required string AppPackage { get; init; }

    public required string VersionCode { get; init; }

    public required string VersionName { get; init; }

    /// <summary>The version of the Watch Face Format.</summary>
    public required int FormatVersion { get; init; }

    public required string NeutralLanguage { get; init; }

    /// <summary>What the watch calls the face, by language. The neutral one is always there.</summary>
    public required IReadOnlyDictionary<string, string> Titles { get; init; }

    /// <summary>The app's own complications, which the face can name.</summary>
    public required IReadOnlyList<GlanceItem> Complications { get; init; }

    public required string Aapt2 { get; init; }

    /// <summary>The android.jar of the version that the app is built for.</summary>
    public required string PlatformJar { get; init; }

    public required string ZipAlign { get; init; }

    public required string Java { get; init; }

    public required string ApkSigner { get; init; }

    public required string KeyStore { get; init; }

    public required string KeyAlias { get; init; }

    /// <summary>The app's copy of Google's validator. Null for the one that the tool downloads.</summary>
    public string? Validator { get; init; }

    public static WatchFaceSettings Read(string path)
    {
        var file = SettingsFile.Read(path);
        var neutralLanguage = file.Get("neutral-language")!;
        return new WatchFaceSettings
        {
            Project = file.Get("project")!,
            HelpLink = file.Get("help-link")!,
            Folder = file.Get("folder")!,
            Output = file.Get("output")!,
            AppPackage = file.Get("app-package")!,
            VersionCode = file.Get("version-code")!,
            VersionName = file.Get("version-name")!,
            FormatVersion = int.Parse(file.Get("format-version")!, CultureInfo.InvariantCulture),
            NeutralLanguage = neutralLanguage,
            Titles = file.GetAll("title").Select(line => line.Split('\t')).ToDictionary(
                fields => fields.Length > 1 ? fields[1].Trim() : neutralLanguage, fields => fields[0].Trim()),
            Complications = [.. file.GetAll("complication").Select(line => GlanceItem.Read(line, isCard: false))],
            Aapt2 = file.Get("aapt2")!,
            PlatformJar = file.Get("platform-jar")!,
            ZipAlign = file.Get("zipalign")!,
            Java = file.Get("java")!,
            ApkSigner = file.Get("apksigner")!,
            KeyStore = file.Get("key-store")!,
            KeyAlias = file.Get("key-alias")!,
            Validator = file.Get("validator"),
        };
    }
}
