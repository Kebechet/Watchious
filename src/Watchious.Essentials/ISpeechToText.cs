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
    /// <param name="prompt">What to say, for the watches that show it. An Apple Watch doesn't.</param>
    /// <param name="culture">
    /// The language that the user speaks, on Wear OS. Without it the watch's own, as always on an Apple Watch.
    /// </param>
    /// <param name="suggestions">Answers to choose from instead of speaking, on an Apple Watch.</param>
    /// <param name="cancellationToken">Closes the watch's screen again.</param>
    /// <returns>What the user said, or null when the user went back without a text.</returns>
    /// <exception cref="FeatureNotSupportedException">The watch has no voice input.</exception>
    /// <exception cref="InvalidOperationException">The app isn't on the screen.</exception>
    Task<string?> ListenAsync(
        string? prompt = null,
        CultureInfo? culture = null,
        IReadOnlyList<string>? suggestions = null,
        CancellationToken cancellationToken = default);
}
