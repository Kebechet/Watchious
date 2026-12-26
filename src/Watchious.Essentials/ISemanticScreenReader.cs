namespace Watchious.Essentials;

/// <summary>MAUI's ISemanticScreenReader: has the watch's screen reader say something.</summary>
public interface ISemanticScreenReader
{
    /// <summary>
    /// Has VoiceOver or TalkBack say a short text about something that changed elsewhere on the page ("Set saved").
    /// </summary>
    /// <remarks>Nothing happens while the screen reader is off: to speak then too, use ITextToSpeech.</remarks>
    /// <param name="text">What to say.</param>
    void Announce(string text);
}
