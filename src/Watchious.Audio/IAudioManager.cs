namespace Watchious.Audio;

/// <summary>
/// Plays sounds and records with the microphone, in the shape of Plugin.Maui.Audio: AVAudioPlayer and AVAudioRecorder on watchOS,
/// MediaPlayer and MediaRecorder on Wear OS.
/// </summary>
/// <remarks>
/// <code>
/// await using var file = await FileSystem.OpenAppPackageFileAsync("beep.wav");
/// beep = Audio.CreatePlayer(file);
/// beep.Play();
/// </code>
/// </remarks>
public interface IAudioManager
{
    /// <summary>What a player goes by that is created without options.</summary>
    AudioPlayerOptions DefaultPlayerOptions { get; set; }

    /// <summary>What a recorder goes by that is created without options.</summary>
    AudioRecorderOptions DefaultRecorderOptions { get; set; }

    /// <summary>
    /// Creates a player for a short sound, such as a file of the app from IFileSystem.OpenAppPackageFileAsync. It reads the stream to its
    /// end at once and keeps the sound in memory.
    /// </summary>
    /// <remarks>
    /// Both watches play WAV, MP3 and AAC (.m4a). The page disposes the player when it is disposed.
    /// </remarks>
    /// <param name="audioStream">The sound. The caller closes the stream.</param>
    /// <param name="options">How it plays. DefaultPlayerOptions without any.</param>
    /// <returns>The player, which waits for Play.</returns>
    /// <exception cref="FailedToLoadAudioException">The watch can't play it.</exception>
    IAudioPlayer CreatePlayer(Stream audioStream, AudioPlayerOptions? options = null);

    /// <summary>Creates a player for a file on the watch, such as a recording. The watch reads the file while it plays.</summary>
    /// <param name="filePath">The file's full path. For a file of the app's Resources/Raw folder there is the other overload.</param>
    /// <param name="options">How it plays. DefaultPlayerOptions without any.</param>
    /// <returns>The player, which waits for Play.</returns>
    /// <exception cref="FileNotFoundException">There is no such file.</exception>
    /// <exception cref="FailedToLoadAudioException">The watch can't play it.</exception>
    Task<IAudioPlayer> CreatePlayerFromFileAsync(string filePath, AudioPlayerOptions? options = null);

    /// <summary>Creates a recorder. The user is asked for the microphone when it starts for the first time.</summary>
    /// <remarks>
    /// The app says why it needs the microphone in its project:
    /// <code>
    /// &lt;WatchiousUsageDescription Include="Microphone" Text="Records your voice memos." /&gt;
    /// </code>
    /// </remarks>
    /// <param name="options">How it records. DefaultRecorderOptions without any.</param>
    /// <returns>The recorder, which waits for StartAsync.</returns>
    IAudioRecorder CreateRecorder(AudioRecorderOptions? options = null);
}
