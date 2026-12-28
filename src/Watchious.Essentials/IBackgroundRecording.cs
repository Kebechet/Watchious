namespace Watchious.Essentials;

// The Wear OS host's foreground service for Watchious.Audio, with which a recording goes on off the screen. Nobody registers it
// elsewhere.
internal interface IBackgroundRecording
{
    // Whether the app's project has WatchiousBackgroundRecording.
    bool IsDeclared { get; }

    // The ongoing activity's text, and the page that it opens.
    Task StartAsync(string? text, string? route);

    void Stop();
}
