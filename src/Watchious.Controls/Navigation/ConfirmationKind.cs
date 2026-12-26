namespace Watchious.Navigation;

/// <summary>What IDialogService.DisplayConfirmationAsync tells the user.</summary>
public enum ConfirmationKind
{
    /// <summary>The action worked: "Saved".</summary>
    Success,

    /// <summary>It didn't: "Couldn't connect".</summary>
    Failure,

    /// <summary>
    /// The next step happens on the phone: "Continue on your phone". This only tells the user; it opens nothing there.
    /// </summary>
    OpenOnPhone,
}
