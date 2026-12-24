namespace Watchious.Navigation;

// What IDialogService.DisplayConfirmationAsync tells the user.
public enum ConfirmationKind
{
    // The action worked: "Saved".
    Success,

    // It didn't: "Couldn't connect".
    Failure,

    // The next step happens on the phone: "Continue on your phone". This only tells the user; it opens nothing there.
    OpenOnPhone,
}
