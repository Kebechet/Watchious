namespace Watchious.Controls;

/// <summary>How far the crown turns for one step of a DigitalCrownRotation.</summary>
public enum CrownSensitivity
{
    /// <summary>The farthest, for a few values that are chosen with care.</summary>
    Low,

    /// <summary>Twice as far as with High.</summary>
    Medium,

    /// <summary>The least: one step for each click of the crown on Wear OS.</summary>
    High,
}
