namespace Watchious.Essentials;

/// <summary>MAUI Essentials' IAppInfo: the app's own name and version, as its watch knows them.</summary>
public interface IAppInfo
{
    /// <summary>The app's name, as the watch shows it.</summary>
    string Name { get; }

    /// <summary>The app's id: the bundle identifier on watchOS, the application id on Wear OS.</summary>
    string PackageName { get; }

    /// <summary>The app's version as a text: the project's ApplicationDisplayVersion, such as "1.2.0".</summary>
    string VersionString { get; }

    /// <summary>The app's version, such as 1.2.</summary>
    Version Version { get; }

    /// <summary>The app's build number: the project's ApplicationVersion.</summary>
    string BuildString { get; }

    /// <summary>
    /// Opens the app's page in the settings of a Wear OS watch, where the user allows what they refused before. watchOS has no
    /// such page that an app can open, so it throws FeatureNotSupportedException there: tell the user the way in words, on an
    /// Apple Watch Settings &gt; Privacy &amp; Security, or Settings &gt; Notifications.
    /// </summary>
    void ShowSettingsUI();
}
