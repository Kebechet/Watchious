namespace Watchious.Controls.Graphics;

/// <summary>What is inside a form that crosses itself or is made of several.</summary>
public enum WindingMode
{
    /// <summary>All that the form goes around, unless parts that go the other way around cut it out.</summary>
    NonZero,

    /// <summary>What an odd number of its parts has in it, so that the middle of a ring made of two circles is empty.</summary>
    EvenOdd,
}
