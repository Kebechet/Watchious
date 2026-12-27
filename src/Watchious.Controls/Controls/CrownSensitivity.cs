namespace Watchious.Controls;

/// <summary>How far the crown turns for one step of a DigitalCrownRotation.</summary>
/// <remarks>
/// The crown of an Apple Watch is finer than that of a Wear OS watch, which clicks about 24 times in a whole turn: with High a turn is about
/// 75 steps on the one and 24 on the other, with Medium 12 and with Low 4 on both.
/// </remarks>
public enum CrownSensitivity
{
    /// <summary>The farthest, for a few values that are chosen with care: about a quarter of a turn, six clicks on Wear OS.</summary>
    Low,

    /// <summary>For values that are easy to hit, such as minutes: two clicks on Wear OS.</summary>
    Medium,

    /// <summary>The least, to get far with a turn or to scroll: one step for each click of the crown on Wear OS.</summary>
    High,
}
