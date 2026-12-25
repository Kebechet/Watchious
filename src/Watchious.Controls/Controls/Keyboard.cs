namespace Watchious.Controls;

// What a TextField is for, so that the watch can offer the keys for it, under MAUI's names.
public enum Keyboard
{
    // Words and sentences.
    Default,

    // No corrections and no capital letters by themselves: a name to sign in with, a code.
    Plain,

    // Digits and a decimal separator. ⚠️ An Apple Watch shows its letters first, so a Picker, Stepper, Slider or DigitalCrownRotation is
    // the better way to a number there.
    Numeric,

    Telephone,

    Email,

    Url,
}
