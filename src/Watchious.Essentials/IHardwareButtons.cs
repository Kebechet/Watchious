namespace Watchious.Essentials;

/// <summary>
/// The extra buttons of a Wear OS watch, which an app can use while it is on the screen: a lap in a workout, or a timer that is
/// stopped by feel. IsSupported is false on a watch without any, and on every Apple Watch.
/// </summary>
/// <remarks>
/// The power button and the back button always belong to the watch. Many watches have no other, so whatever an extra button does
/// must also work on the screen.
/// </remarks>
public interface IHardwareButtons
{
    /// <summary>Whether the watch has an extra button.</summary>
    bool IsSupported { get; }

    /// <summary>The extra buttons that the watch has.</summary>
    IReadOnlyList<HardwareButtonInfo> Buttons { get; }

    /// <summary>
    /// The user has pressed an extra button. Raised on the main thread; a page updates itself through InvokeAsync.
    /// </summary>
    /// <remarks>
    /// A handler that uses the press sets IsHandled, before its first await. A press that no handler uses goes on to Android, as
    /// any other key does.
    /// </remarks>
    event EventHandler<HardwareButtonPressedEventArgs>? ButtonPressed;
}

/// <summary>An extra button, by the number that the watch's maker gave it.</summary>
public enum HardwareButton
{
    /// <summary>The first one, Android's KEYCODE_STEM_1.</summary>
    Stem1,

    /// <summary>The second one, Android's KEYCODE_STEM_2.</summary>
    Stem2,

    /// <summary>The third one, Android's KEYCODE_STEM_3.</summary>
    Stem3,
}

/// <summary>Where an extra button is, as the user holds the watch. All but the button is null when the watch doesn't tell.</summary>
/// <param name="Button">The button.</param>
/// <param name="Label">Its place in the user's language, such as "Top right", to tell the user which one to press.</param>
/// <param name="X">How far it is from the screen's left edge, in the units of the controls' sizes.</param>
/// <param name="Y">How far it is from the screen's top edge, in the same units.</param>
public sealed record HardwareButtonInfo(HardwareButton Button, string? Label, double? X, double? Y);

/// <summary>What IHardwareButtons.ButtonPressed tells.</summary>
/// <param name="button">The button that was pressed.</param>
public sealed class HardwareButtonPressedEventArgs(HardwareButton button) : EventArgs
{
    /// <summary>The button that was pressed.</summary>
    public HardwareButton Button { get; } = button;

    /// <summary>Whether the app has used the press, so that the watch does nothing else with it.</summary>
    public bool IsHandled { get; set; }
}
