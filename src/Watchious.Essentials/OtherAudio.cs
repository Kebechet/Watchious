namespace Watchious.Essentials;

/// <summary>What happens to the audio of other apps while the app plays a sound or speaks.</summary>
public enum OtherAudio
{
    /// <summary>Both play, as for a beep.</summary>
    KeepsPlaying,

    /// <summary>It is quieter until the sound has ended, as for a coach's words.</summary>
    GetsQuieter,

    /// <summary>It pauses, as for a voice memo that the user wants to hear. Most apps go on when the sound has ended.</summary>
    Pauses,
}
