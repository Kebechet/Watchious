namespace Watchious.Controls.Graphics;

/// <summary>A rectangle on a canvas.</summary>
/// <param name="X">Its left end.</param>
/// <param name="Y">Its top end.</param>
/// <param name="Width">How wide it is.</param>
/// <param name="Height">How high it is.</param>
public readonly record struct RectF(float X, float Y, float Width, float Height)
{
    /// <summary>Its left end.</summary>
    public float Left => X;

    /// <summary>Its top end.</summary>
    public float Top => Y;

    /// <summary>Its right end.</summary>
    public float Right => X + Width;

    /// <summary>Its bottom end.</summary>
    public float Bottom => Y + Height;

    /// <summary>The point in its middle.</summary>
    public PointF Center => new(X + Width / 2, Y + Height / 2);

    /// <summary>A larger rectangle around the same middle, or with numbers less than 0 a smaller one.</summary>
    /// <param name="width">How much further it reaches to the left and to the right.</param>
    /// <param name="height">How much further it reaches up and down.</param>
    /// <returns>The other rectangle.</returns>
    public RectF Inflate(float width, float height)
    {
        return new RectF(X - width, Y - height, Width + 2 * width, Height + 2 * height);
    }

    /// <summary>The same rectangle in another place.</summary>
    /// <param name="dx">How far to the right.</param>
    /// <param name="dy">How far down.</param>
    /// <returns>The other rectangle.</returns>
    public RectF Offset(float dx, float dy)
    {
        return new RectF(X + dx, Y + dy, Width, Height);
    }
}
