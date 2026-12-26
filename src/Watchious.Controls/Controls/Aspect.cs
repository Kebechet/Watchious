namespace Watchious.Controls;

/// <summary>
/// MAUI's Aspect: how an Image draws its picture into its own area. All but Fill keep the picture's proportions.
/// </summary>
public enum Aspect
{
    /// <summary>All of the picture, with an empty strip on two sides when the area has other proportions.</summary>
    AspectFit,

    /// <summary>The whole area, with the parts of the picture cut off that are outside of it.</summary>
    AspectFill,

    /// <summary>The whole area, with the picture stretched to its proportions.</summary>
    Fill,

    /// <summary>The picture in its own size, in the middle, with the parts cut off that are outside of the area.</summary>
    Center,
}
