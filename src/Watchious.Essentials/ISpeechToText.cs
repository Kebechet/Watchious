using System.Globalization;

namespace Watchious.Essentials;

/// <summary>
/// Asks the user for some spoken words. The watch opens its own screen for them, and their text comes back.
/// </summary>
/// <remarks>
/// It needs no permission, as the watch's own screen listens and not the app. The user can also type there. Unlike the MAUI Community
/// Toolkit's ISpeechToText it gives no partial results, which an Apple Watch doesn't have. A question waits until the one before it is
/// answered.
/// </remarks>
public interface ISpeechToText
{
    /// <summary>Opens the watch's voice input, and waits for the text.</summary>
    /// <param name="options">What the user is asked, and in which language.</param>
    /// <param name="cancellationToken">Closes the watch's screen again.</param>
    /// <returns>What the user said, or null when the user went back without a text.</returns>
    /// <exception cref="FeatureNotSupportedException">The watch has no voice input.</exception>
    /// <exception cref="InvalidOperationException">The app isn't on the screen.</exception>
    Task<string?> ListenAsync(SpeechToTextOptions? options = null, CancellationToken cancellationToken = default);
}

/// <summary>What the user is asked to say.</summary>
public sealed class SpeechToTextOptions
{
    /// <summary>What to say, for the watches that show it. An Apple Watch doesn't.</summary>
    public string? Prompt { get; set; }

    /// <summary>The language that the user speaks, on Wear OS. The watch's own when null, and always on an Apple Watch.</summary>
    public CultureInfo? Culture { get; set; }

    /// <summary>Answers to choose from instead of speaking, on an Apple Watch.</summary>
    public IReadOnlyList<string> Suggestions { get; set; } = [];
}
