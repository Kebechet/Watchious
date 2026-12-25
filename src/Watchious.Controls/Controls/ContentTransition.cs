namespace Watchious.Controls;

// How a Label gets from its old text to its new one.
public enum ContentTransition
{
    // At once.
    Identity,

    // For a number: the digits that change roll to the new ones, up to a larger number and down to a smaller one.
    NumericText,
}
