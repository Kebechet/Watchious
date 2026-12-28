namespace Watchious.Audio;

/// <summary>One sound, from IAudioManager.CreatePlayer. Times are in seconds.</summary>
/// <remarks>
/// ⚠️ With the wrist down an Apple Watch plays only for an app that runs then, as during a workout, and whose project has the
/// background mode:
/// <code>
/// &lt;WatchiousBackgroundMode Include="audio" /&gt;
/// </code>
/// </remarks>
public interface IAudioPlayer : IDisposable
{
    /// <summary>How long the sound is.</summary>
    double Duration { get; }

    /// <summary>Where in the sound it is.</summary>
    double CurrentPosition { get; }

    /// <summary>How loud, from 0 to 1, which is the watch's own volume. 1 at first.</summary>
    double Volume { get; set; }

    /// <summary>From -1, only left, to 1, only right, for headphones. 0 at first.</summary>
    double Balance { get; set; }

    /// <summary>How fast, from 0.5 to 2, at the same pitch. 1 at first.</summary>
    double Speed { get; set; }

    /// <summary>Whether it begins again at its end, until Pause or Stop.</summary>
    bool Loop { get; set; }

    /// <summary>Whether it plays: from Play until its end, Pause, Stop or an interruption.</summary>
    bool IsPlaying { get; }

    /// <summary>Plays from CurrentPosition. A sound that plays already begins again.</summary>
    void Play();

    /// <summary>Plays from CurrentPosition, and waits for the sound's end.</summary>
    /// <remarks>
    /// <code>
    /// await beep.PlayAsync();
    /// await TextToSpeech.SpeakAsync("Go");
    /// </code>
    /// </remarks>
    /// <param name="cancellationToken">Stops the sound.</param>
    /// <returns>A task that ends when the sound does, or when Pause, Stop, Dispose or an interruption ends it.</returns>
    /// <exception cref="OperationCanceledException">It was cancelled.</exception>
    Task PlayAsync(CancellationToken cancellationToken = default);

    /// <summary>Stays at CurrentPosition, from where Play goes on.</summary>
    void Pause();

    /// <summary>Ends the sound and goes back to its beginning.</summary>
    void Stop();

    /// <summary>Goes to a place in the sound, also while it plays.</summary>
    /// <param name="position">In seconds from the beginning.</param>
    void Seek(double position);

    /// <summary>
    /// The sound has played to its end, not raised for Stop. Raised on any thread. Subscribers unsubscribe when they are disposed.
    /// </summary>
    event EventHandler? PlaybackEnded;

    /// <summary>
    /// The watch paused the sound: somebody called, another app plays, or the watch lets the app play nothing now. Play goes on where it
    /// was. Raised on any thread. Subscribers unsubscribe when they are disposed.
    /// </summary>
    event EventHandler? Interrupted;
}

/// <summary>How a sound plays.</summary>
public sealed class AudioPlayerOptions
{
    /// <summary>What happens to the music or podcast of another app meanwhile. It keeps playing by default.</summary>
    public OtherAudio OtherAudio { get; init; }
}

/// <summary>What happens to the audio of other apps while the app plays a sound.</summary>
public enum OtherAudio
{
    /// <summary>Both play, as for a beep.</summary>
    KeepsPlaying,

    /// <summary>It is quieter until the sound has ended, as for a coach's words.</summary>
    GetsQuieter,

    /// <summary>It pauses, as for a voice memo that the user wants to hear. Most apps go on when the sound has ended.</summary>
    Pauses,
}
