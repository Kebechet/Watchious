using Watchious.Controls;

namespace Watchious.Navigation;

// MAUI's dialogs (Page.DisplayAlertAsync and the like) as a service, so that a page, a component or another service can ask the
// user something, from any thread:
//     var isDeleting = await Dialogs.DisplayAlertAsync("Delete this workout?", "It can't be undone.", "Delete", "Cancel", isDestructive: true);
// One dialog shows at a time, over the page, and the next one waits for its answer. Closing a dialog in the watch's own way, such
// as a swipe on Wear OS, is the answer of its cancel button.
public interface IDialogService
{
    // Something to read, with one button.
    Task DisplayAlertAsync(string title, string? message, string cancel);

    // True for accept. ⚠️ Wear OS shows accept and cancel as ✓ and ✕, as its own dialogs do (TalkBack reads the texts), so the
    // title has to ask what these two answer. DisplayActionSheetAsync shows its texts on both watches.
    // isDestructive: accept deletes something, so it has the color for that.
    Task<bool> DisplayAlertAsync(string title, string? message, string accept, string cancel, bool isDestructive = false);

    // A list of choices. Returns the text of the chosen button, which is cancel when the user closed the dialog.
    Task<string?> DisplayActionSheetAsync(string title, string? cancel, string? destructive, params string[] buttons);

    // A line of text from the watch's keyboard, dictation or handwriting. Null for cancel. Without their texts the buttons say "OK"
    // and "Cancel", or the app's words for them (WatchiousAppBuilder.UseWatchiousTexts). maxLength and keyboard are TextField's.
    Task<string?> DisplayPromptAsync(
        string title,
        string? message = null,
        string? accept = null,
        string? cancel = null,
        string? placeholder = null,
        int maxLength = int.MaxValue,
        Keyboard keyboard = Keyboard.Default,
        string initialValue = "");

    // Tells how something went, and closes by itself. The task completes once it has closed, so what follows, such as going back,
    // waits for it. Without a duration it shows for the platform's own time: about 2 seconds on watchOS, 4 on Wear OS.
    // Success and Failure also play their haptic, so don't play one with IHaptics.
    Task DisplayConfirmationAsync(ConfirmationKind kind, string text, TimeSpan? duration = null);
}
