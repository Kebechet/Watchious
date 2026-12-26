namespace Watchious.Controls;

/// <summary>How a Label gets from its old text to its new one.</summary>
public enum ContentTransition
{
    /// <summary>At once.</summary>
    Identity,

    /// <summary>
    /// For a number: the digits that change roll to the new ones, up to a larger number and down to a smaller one.
    /// </summary>
    NumericText,
}
