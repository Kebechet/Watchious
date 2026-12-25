namespace Watchious.Essentials;

// MAUI's ISemanticScreenReader.
public interface ISemanticScreenReader
{
    // Has VoiceOver or TalkBack say a short text about something that changed elsewhere on the page ("Set saved"). Nothing happens
    // while the screen reader is off: to speak then too, use ITextToSpeech.
    void Announce(string text);
}
