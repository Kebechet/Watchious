using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Watchious.Doctor.Glance;

namespace Watchious.Doctor.WatchFace;

/// <summary>What aapt2 makes the face's APK of: the app's files and a manifest. The face has a package of its own and no code.</summary>
internal static class WatchFaceFiles
{
    public const string Manifest = "AndroidManifest.xml";

    // WatchiousWatchFace.java compares it with the one in the app's manifest.
    private const string FingerprintName = "com.kebechet.watchious.watch_face";

    /// <summary>The files by their name in the output. Null after a problem.</summary>
    public static (IReadOnlyDictionary<string, byte[]> Files, string Fingerprint)? Create(WatchFaceSettings settings, List<WatchFaceProblem> problems)
    {
        if (!File.Exists(Path.Combine(settings.Folder, "raw", "watchface.xml")))
        {
            problems.Add(new WatchFaceProblem($"the WatchiousWatchFace needs the file raw/watchface.xml in the folder {settings.Folder}, in the Watch Face Format."));
            return null;
        }

        var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        var isEditable = false;
        foreach (var path in Directory.EnumerateFiles(settings.Folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var name = Path.GetRelativePath(settings.Folder, path).Replace('\\', '/');
            // Such as .DS_Store, which aapt2 refuses.
            if (Path.GetFileName(name).StartsWith('.'))
            {
                continue;
            }

            if (!name.StartsWith("raw", StringComparison.Ordinal) || !name.EndsWith(".xml", StringComparison.Ordinal))
            {
                files[$"res/{name}"] = File.ReadAllBytes(path);
                continue;
            }

            var definition = WatchFaceDefinition.Read(path, settings, problems);
            if (definition is not null)
            {
                files[$"res/{name}"] = Encode(definition);
                isEditable |= XDocument.Parse(definition).Descendants().Any(element => element.Name == "UserConfigurations" || element.Name == "ComplicationSlot");
            }
        }

        if (!files.ContainsKey("res/xml/watch_face_info.xml"))
        {
            files["res/xml/watch_face_info.xml"] = Encode(CreateInfo(isEditable));
            if (!files.Keys.Any(name => name.StartsWith("res/drawable", StringComparison.Ordinal) && Path.GetFileNameWithoutExtension(name) == "preview"))
            {
                problems.Add(new WatchFaceProblem(
                    $"the WatchiousWatchFace needs a picture of the face for the watch's list of faces: drawable/preview.png in the folder {settings.Folder}."));
            }
        }

        if (problems.Count > 0)
        {
            return null;
        }

        foreach (var (language, title) in settings.Titles)
        {
            files[$"res/{WearOSGlanceFiles.FolderOf(language, settings.NeutralLanguage)}/watchious_watch_face.xml"] = Encode(CreateTitle(title));
        }

        var fingerprint = CreateFingerprint(files, settings.FormatVersion);
        files[Manifest] = Encode(CreateManifest(settings, fingerprint));
        return (files, fingerprint);
    }

    /// <summary>What the app's own manifest needs: the installation of the face, and its update with the app.</summary>
    // https://developer.android.com/training/wearables/watch-face-push/wear-os-app#supply-default-watch-face
    public static string CreateAppManifest(string appPackage, string token, string fingerprint)
    {
        return $"""
                <meta-data android:name="com.google.android.wearable.marketplace.DEFAULT_WATCHFACE_VALIDATION_TOKEN" android:value="{SecurityElement.Escape(token)}" />
                <meta-data android:name="{FingerprintName}" android:value="{fingerprint}" />
                <receiver android:name="{WearOSGlanceFiles.Package}.WatchiousWatchFace" android:process=":glance" android:exported="false">
                  <intent-filter>
                    <action android:name="android.intent.action.MY_PACKAGE_REPLACED" />
                  </intent-filter>
                </receiver>
                <provider android:name="{WearOSGlanceFiles.Package}.WatchiousWatchFaceCheck" android:authorities="{appPackage}.watchious.watchface" android:exported="false" />

            """;
    }

    // https://developer.android.com/training/wearables/wff/setup and https://developer.android.com/training/wearables/watch-face-push
    private static string CreateManifest(WatchFaceSettings settings, string fingerprint)
    {
        return $"""
            <?xml version="1.0" encoding="utf-8"?>
            <manifest xmlns:android="http://schemas.android.com/apk/res/android" package="{settings.AppPackage}.watchfacepush.watchious"
                      android:versionCode="{SecurityElement.Escape(settings.VersionCode)}" android:versionName="{SecurityElement.Escape(settings.VersionName)}">
              <uses-sdk android:minSdkVersion="{FirstAndroidOf(settings.FormatVersion)}" android:targetSdkVersion="36" />
              <uses-feature android:name="android.hardware.type.watch" />
              <application android:label="@string/watchious_watch_face" android:hasCode="false">
                <property android:name="com.google.wear.watchface.format.version" android:value="{settings.FormatVersion}" />
                <property android:name="{FingerprintName}" android:value="{fingerprint}" />
              </application>
            </manifest>

            """;
    }

    // Version 1 came with Android 13, and each Android since then has the next one: https://developer.android.com/training/wearables/wff
    private static int FirstAndroidOf(int formatVersion)
    {
        return 32 + formatVersion;
    }

    private static string CreateInfo(bool isEditable)
    {
        return $"""
            <?xml version="1.0" encoding="utf-8"?>
            <WatchFaceInfo>
              <Preview value="@drawable/preview" />
              <Editable value="{(isEditable ? "true" : "false")}" />
            </WatchFaceInfo>

            """;
    }

    private static string CreateTitle(string title)
    {
        return $"""
            <?xml version="1.0" encoding="utf-8"?>
            <resources>
              <string name="watchious_watch_face" formatted="false">{WearOSGlanceFiles.Escape(title)}</string>
            </resources>

            """;
    }

    // Without the app's version, so that an update of the app with the same face leaves it alone.
    private static string CreateFingerprint(IReadOnlyDictionary<string, byte[]> files, int formatVersion)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encode($"{formatVersion}"));
        foreach (var (name, content) in files)
        {
            hash.AppendData(Encode($"\n{name} {content.Length}\n"));
            hash.AppendData(content);
        }

        // With a letter in front, as Android reads a value of digits as a number.
        return "f" + Convert.ToHexStringLower(hash.GetHashAndReset())[..16];
    }

    private static byte[] Encode(string text)
    {
        return Encoding.UTF8.GetBytes(text.ReplaceLineEndings("\n"));
    }
}
