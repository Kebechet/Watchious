namespace Watchious.Controls;

// MAUI's Aspect: how an Image draws its picture into its own area. All but Fill keep the picture's proportions.
public enum Aspect
{
    // All of the picture, with an empty strip on two sides when the area has other proportions.
    AspectFit,

    // The whole area, with the parts of the picture cut off that are outside of it.
    AspectFill,

    // The whole area, with the picture stretched to its proportions.
    Fill,

    // The picture in its own size, in the middle, with the parts cut off that are outside of the area.
    Center,
}
