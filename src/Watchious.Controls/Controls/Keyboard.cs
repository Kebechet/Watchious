namespace Watchious.Controls;

/// <summary>What a TextField is for, so that the watch can offer the keys for it, under MAUI's names.</summary>
public enum Keyboard
{
    /// <summary>Words and sentences.</summary>
    Default,

    /// <summary>No corrections and no capital letters by themselves: a name to sign in with, a code.</summary>
    Plain,

    /// <summary>
    /// Digits and a decimal separator. ⚠️ An Apple Watch shows its letters first, so a Picker, Stepper, Slider or
    /// DigitalCrownRotation is the better way to a number there.
    /// </summary>
    Numeric,

    /// <summary>A phone number.</summary>
    Telephone,

    /// <summary>An e-mail address.</summary>
    Email,

    /// <summary>A web address.</summary>
    Url,
}
