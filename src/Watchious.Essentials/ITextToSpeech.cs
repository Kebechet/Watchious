namespace Watchious.Essentials;

/// <summary>
/// MAUI Essentials' ITextToSpeech: AVSpeechSynthesizer on watchOS, Android's TextToSpeech on Wear OS. SpeakAsync completes once
/// the text has been spoken; cancelling stops the speech and cancels the task.
/// </summary>
/// <remarks>
/// A watch without a speech engine throws FeatureNotSupportedException. Wear OS speaks at most 4,000 characters at a time and
/// throws ArgumentException for a longer text (<see href="https://github.com/Kebechet/Watchious/issues/31" />).
/// </remarks>
public interface ITextToSpeech
{
    /// <summary>The languages that the watch can speak.</summary>
    /// <returns>The languages.</returns>
    Task<IEnumerable<Locale>> GetLocalesAsync();

    /// <summary>Speaks a text.</summary>
    /// <param name="text">What to say.</param>
    /// <param name="options">The voice's language, pitch and volume.</param>
    /// <param name="cancelToken">Stops the speech.</param>
    /// <returns>A task that completes once the text has been spoken.</returns>
    Task SpeakAsync(string text, SpeechOptions? options = null, CancellationToken cancelToken = default);
}

/// <summary>How a text is spoken.</summary>
public sealed class SpeechOptions
{
    /// <summary>How high the voice is, from 0 to 2; 1 is the voice's own.</summary>
    public float? Pitch { get; set; }

    /// <summary>How loud the voice is, from 0 to 1.</summary>
    public float? Volume { get; set; }

    /// <summary>The language: one of GetLocalesAsync's, or the watch's language when null.</summary>
    public Locale? Locale { get; set; }
}

/// <summary>A language the watch can speak, such as Language "en" and Country "US".</summary>
/// <param name="Language">The language's code.</param>
/// <param name="Country">The country's code, or null.</param>
/// <param name="Name">The language's name.</param>
/// <param name="Id">The platform's own id of the voice.</param>
public sealed record Locale(string Language, string? Country, string Name, string Id);
