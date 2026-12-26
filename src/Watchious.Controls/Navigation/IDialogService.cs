using Watchious.Controls;

namespace Watchious.Navigation;

/// <summary>
/// MAUI's dialogs (Page.DisplayAlertAsync and the like) as a service, so that a page, a component or another service can ask
/// the user something, from any thread.
/// </summary>
/// <remarks>
/// <code>
/// var isDeleting = await Dialogs.DisplayAlertAsync("Delete this workout?", "It can't be undone.", "Delete", "Cancel", isDestructive: true);
/// </code>
/// One dialog shows at a time, over the page, and the next one waits for its answer. Closing a dialog in the watch's own way,
/// such as a swipe on Wear OS, is the answer of its cancel button.
/// </remarks>
public interface IDialogService
{
    /// <summary>Shows something to read, with one button.</summary>
    /// <param name="title">The first line.</param>
    /// <param name="message">More about it.</param>
    /// <param name="cancel">The button's text.</param>
    /// <returns>A task that ends when the user closes the dialog.</returns>
    Task DisplayAlertAsync(string title, string? message, string cancel);

    /// <summary>Asks a question with two answers.</summary>
    /// <remarks>
    /// ⚠️ Wear OS shows accept and cancel as ✓ and ✕, as its own dialogs do (TalkBack reads the texts), so the title has to ask
    /// what these two answer. DisplayActionSheetAsync shows its texts on both watches.
    /// </remarks>
    /// <param name="title">The question.</param>
    /// <param name="message">More about it.</param>
    /// <param name="accept">The text of the button that accepts.</param>
    /// <param name="cancel">The text of the button that doesn't.</param>
    /// <param name="isDestructive">Accept deletes something, so it has the color for that.</param>
    /// <returns>True for accept.</returns>
    Task<bool> DisplayAlertAsync(string title, string? message, string accept, string cancel, bool isDestructive = false);

    /// <summary>Shows a list of choices.</summary>
    /// <param name="title">What to choose.</param>
    /// <param name="cancel">The text of the button that chooses nothing. Null for none.</param>
    /// <param name="destructive">The text of a button that deletes something, in the color for that. Null for none.</param>
    /// <param name="buttons">The texts of the other choices.</param>
    /// <returns>The text of the chosen button, which is cancel when the user closed the dialog.</returns>
    Task<string?> DisplayActionSheetAsync(string title, string? cancel, string? destructive, params string[] buttons);

    /// <summary>Asks for a line of text from the watch's keyboard, dictation or handwriting.</summary>
    /// <param name="title">What to write.</param>
    /// <param name="message">More about it.</param>
    /// <param name="accept">
    /// The text of the button that accepts. Without it "OK", or the app's word for it (WatchiousAppBuilder.UseWatchiousTexts).
    /// </param>
    /// <param name="cancel">The text of the button that doesn't. Without it "Cancel", or the app's word for it.</param>
    /// <param name="placeholder">The text in the empty field.</param>
    /// <param name="maxLength">How long the text may be, as TextField's MaxLength.</param>
    /// <param name="keyboard">What the text is for, as TextField's Keyboard.</param>
    /// <param name="initialValue">The text to start from.</param>
    /// <returns>The text, or null for cancel.</returns>
    Task<string?> DisplayPromptAsync(
        string title,
        string? message = null,
        string? accept = null,
        string? cancel = null,
        string? placeholder = null,
        int maxLength = int.MaxValue,
        Keyboard keyboard = Keyboard.Default,
        string initialValue = "");

    /// <summary>Tells how something went, and closes by itself.</summary>
    /// <remarks>Success and Failure also play their haptic, so don't play one with IHaptics.</remarks>
    /// <param name="kind">What to tell.</param>
    /// <param name="text">A word or two.</param>
    /// <param name="duration">
    /// How long it shows. Without one it shows for the platform's own time: about 2 seconds on watchOS, 4 on Wear OS.
    /// </param>
    /// <returns>A task that ends once it has closed, so what follows, such as going back, waits for it.</returns>
    Task DisplayConfirmationAsync(ConfirmationKind kind, string text, TimeSpan? duration = null);
}
