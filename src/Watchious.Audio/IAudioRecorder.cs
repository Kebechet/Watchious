namespace Watchious.Audio;

/// <summary>Records with the watch's microphone, from IAudioManager.CreateRecorder.</summary>
/// <remarks>
/// <code>
/// await recorder.StartAsync();
/// var memo = await recorder.StopAsync();
/// player = Audio.CreatePlayer(memo.GetAudioStream());
/// </code>
/// It writes AAC in an .m4a file. Other apps' audio pauses meanwhile, and an Apple Watch plays no haptics.
/// </remarks>
public interface IAudioRecorder : IDisposable
{
    /// <summary>Whether this watch has a microphone.</summary>
    bool CanRecordAudio { get; }

    /// <summary>Whether it records: from StartAsync until StopAsync or an interruption.</summary>
    bool IsRecording { get; }

    /// <summary>Records into a new file in the app's cache directory, which the watch may empty when it is short of space.</summary>
    /// <remarks>Asks for the permission on first use.</remarks>
    /// <returns>A task that ends once the watch records.</returns>
    /// <exception cref="Essentials.PermissionException">The user doesn't allow the microphone.</exception>
    /// <exception cref="Essentials.FeatureNotSupportedException">CanRecordAudio is false, or the project doesn't allow Background.</exception>
    /// <exception cref="FailedToStartRecordingException">The watch doesn't give the microphone, as during a call.</exception>
    /// <exception cref="InvalidOperationException">It already records.</exception>
    Task StartAsync();

    /// <summary>Records into a file of the app's choice.</summary>
    /// <remarks>Asks for the permission on first use.</remarks>
    /// <param name="filePath">The full path of a file in an existing folder, such as in IFileSystem.AppDataDirectory. It ends with .m4a.</param>
    /// <returns>A task that ends once the watch records.</returns>
    /// <exception cref="Essentials.PermissionException">The user doesn't allow the microphone.</exception>
    /// <exception cref="Essentials.FeatureNotSupportedException">CanRecordAudio is false, or the project doesn't allow Background.</exception>
    /// <exception cref="FailedToStartRecordingException">The watch doesn't give the microphone, as during a call.</exception>
    /// <exception cref="InvalidOperationException">It already records.</exception>
    Task StartAsync(string filePath);

    /// <summary>Ends the recording.</summary>
    /// <returns>What was recorded, after an interruption what came before it.</returns>
    /// <exception cref="InvalidOperationException">It hasn't been started.</exception>
    Task<FileAudioSource> StopAsync();

    /// <summary>
    /// The watch ended the recording: somebody called, another app took the microphone, or the app isn't on the screen any more and
    /// records without Background. StopAsync gives what was recorded until then. Raised on any thread. Subscribers unsubscribe when
    /// they are disposed.
    /// </summary>
    event EventHandler? Interrupted;
}

/// <summary>How a recorder records.</summary>
public sealed class AudioRecorderOptions
{
    /// <summary>In samples per second. 44,100 by default.</summary>
    public int SampleRate { get; init; } = 44_100;

    /// <summary>In bits per second. 64,000 by default, which are 480 KB a minute.</summary>
    public int BitRate { get; init; } = 64_000;

    /// <summary>
    /// Goes on with the wrist down and behind other apps too, until StopAsync. Null: only while the app is on the screen.
    /// </summary>
    /// <remarks>
    /// The app's project allows it:
    /// <code>
    /// &lt;WatchiousBackgroundRecording&gt;true&lt;/WatchiousBackgroundRecording&gt;
    /// </code>
    /// The recording starts while the app is on the screen.
    /// </remarks>
    public BackgroundRecording? Background { get; init; }
}

/// <summary>A recording that goes on in the background. Wear OS shows it as an ongoing activity on the watch face.</summary>
public sealed class BackgroundRecording
{
    /// <summary>What the app does, such as "Recording a memo", which Wear OS shows under the app's name.</summary>
    public string? Text { get; init; }

    /// <summary>The page that opens when the user taps the ongoing activity on Wear OS.</summary>
    public string? Route { get; init; }
}
