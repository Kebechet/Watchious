namespace Watchious.Essentials;

// MAUI Essentials' IAppInfo: the app's own name and version, as its watch knows them.
public interface IAppInfo
{
    string Name { get; }

    // The bundle identifier on watchOS, the application id on Wear OS.
    string PackageName { get; }

    // ApplicationDisplayVersion, such as "1.2.0".
    string VersionString { get; }

    Version Version { get; }

    // ApplicationVersion, the build number.
    string BuildString { get; }

    // Opens the app's page in the settings of a Wear OS watch, where the user allows what they refused before. watchOS has no
    // such page that an app can open, so it throws FeatureNotSupportedException there: tell the user the way in words, on an
    // Apple Watch Settings > Privacy & Security, or Settings > Notifications.
    void ShowSettingsUI();
}
