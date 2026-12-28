namespace Watchious.Essentials;

/// <summary>
/// MAUI Essentials' ITextToSpeech: AVSpeechSynthesizer on watchOS, Android's TextToSpeech on Wear OS. SpeakAsync completes once
/// the text has been spoken; cancelling stops the speech and cancels the task.
/// </summary>
/// <remarks>
/// A watch without a speech engine throws FeatureNotSupportedException. Texts are spoken one after another, in the order of the
/// calls. Cancelling one stops all of them. A Wear OS watch gets its engine ready as soon as a page injects this service, as the
/// first words after a restart can take ten seconds.
/// </remarks>
public interface ITextToSpeech
{
    /// <summary>The languages that the watch can speak.</summary>
    /// <returns>The languages.</returns>
    Task<IEnumerable<Locale>> GetLocalesAsync();

    /// <summary>Speaks a text.</summary>
    /// <param name="text">What to say.</param>
    /// <param name="options">The voice's language, pitch, volume and speed, and what happens to music meanwhile.</param>
    /// <param name="cancelToken">Stops the speech.</param>
    /// <returns>A task that completes once the text has been spoken.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The pitch, volume or rate isn't in its range.</exception>
    Task SpeakAsync(string text, SpeechOptions? options = null, CancellationToken cancelToken = default);
}

/// <summary>How a text is spoken.</summary>
public sealed class SpeechOptions
{
    /// <summary>How high the voice is, from 0 to 2; 1 is the voice's own.</summary>
    public float? Pitch { get; set; }

    /// <summary>How loud the voice is, from 0 to 1.</summary>
    public float? Volume { get; set; }

    /// <summary>
    /// How fast the voice speaks, from 0.1 to 2: 1 is the voice's own speed, and 2 twice as fast. An Apple Watch doesn't get slower than
    /// about 0.6. When null, a Wear OS watch takes the speech rate of its settings.
    /// </summary>
    public float? Rate { get; set; }

    /// <summary>The language: one of GetLocalesAsync's, or the watch's language when null.</summary>
    public Locale? Locale { get; set; }

    /// <summary>
    /// What happens to music and podcasts meanwhile, of other apps and of this one. They get quieter by default.
    /// </summary>
    public OtherAudio OtherAudio { get; set; } = OtherAudio.GetsQuieter;

    // As in MAUI.
    internal void Validate()
    {
        ThrowIfOutside(Pitch, nameof(Pitch), 0, 2);
        ThrowIfOutside(Volume, nameof(Volume), 0, 1);
        ThrowIfOutside(Rate, nameof(Rate), 0.1f, 2);
    }

    private static void ThrowIfOutside(float? value, string name, float lowest, float highest)
    {
        // Not a comparison that NaN would pass.
        if (value is not null && !(value.Value >= lowest && value.Value <= highest))
        {
            throw new ArgumentOutOfRangeException(name, value, FormattableString.Invariant($"{name} goes from {lowest} to {highest}."));
        }
    }
}

/// <summary>A language the watch can speak, such as Language "en" and Country "US".</summary>
/// <param name="Language">The language's code.</param>
/// <param name="Country">The country's code, or null.</param>
/// <param name="Name">The language's name.</param>
/// <param name="Id">The platform's own id of the voice.</param>
public sealed record Locale(string Language, string? Country, string Name, string Id);
