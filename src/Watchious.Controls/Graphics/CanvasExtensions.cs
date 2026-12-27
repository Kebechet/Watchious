namespace Watchious.Controls.Graphics;

/// <summary>The same drawing with a RectF or a PointF instead of numbers, and circles.</summary>
public static class CanvasExtensions
{
    /// <summary>Draws a straight line.</summary>
    /// <param name="target">The canvas.</param>
    /// <param name="point1">Where it starts.</param>
    /// <param name="point2">Where it ends.</param>
    public static void DrawLine(this ICanvas target, PointF point1, PointF point2)
    {
        target.DrawLine(point1.X, point1.Y, point2.X, point2.Y);
    }

    /// <summary>Draws the outline of a rectangle.</summary>
    /// <param name="target">The canvas.</param>
    /// <param name="rect">The rectangle.</param>
    public static void DrawRectangle(this ICanvas target, RectF rect)
    {
        target.DrawRectangle(rect.X, rect.Y, rect.Width, rect.Height);
    }

    /// <summary>Fills a rectangle.</summary>
    /// <param name="target">The canvas.</param>
    /// <param name="rect">The rectangle.</param>
    public static void FillRectangle(this ICanvas target, RectF rect)
    {
        target.FillRectangle(rect.X, rect.Y, rect.Width, rect.Height);
    }

    /// <summary>Draws the outline of a rectangle with round corners.</summary>
    /// <param name="target">The canvas.</param>
    /// <param name="rect">The rectangle.</param>
    /// <param name="cornerRadius">The radius of its corners.</param>
    public static void DrawRoundedRectangle(this ICanvas target, RectF rect, float cornerRadius)
    {
        target.DrawRoundedRectangle(rect.X, rect.Y, rect.Width, rect.Height, cornerRadius);
    }

    /// <summary>Fills a rectangle with round corners.</summary>
    /// <param name="target">The canvas.</param>
    /// <param name="rect">The rectangle.</param>
    /// <param name="cornerRadius">The radius of its corners.</param>
    public static void FillRoundedRectangle(this ICanvas target, RectF rect, float cornerRadius)
    {
        target.FillRoundedRectangle(rect.X, rect.Y, rect.Width, rect.Height, cornerRadius);
    }

    /// <summary>Draws the outline of an ellipse.</summary>
    /// <param name="target">The canvas.</param>
    /// <param name="rect">The rectangle it is in.</param>
    public static void DrawEllipse(this ICanvas target, RectF rect)
    {
        target.DrawEllipse(rect.X, rect.Y, rect.Width, rect.Height);
    }

    /// <summary>Fills an ellipse.</summary>
    /// <param name="target">The canvas.</param>
    /// <param name="rect">The rectangle it is in.</param>
    public static void FillEllipse(this ICanvas target, RectF rect)
    {
        target.FillEllipse(rect.X, rect.Y, rect.Width, rect.Height);
    }

    /// <summary>Draws the outline of a circle.</summary>
    /// <param name="target">The canvas.</param>
    /// <param name="centerX">How far to the right its middle is.</param>
    /// <param name="centerY">How far down its middle is.</param>
    /// <param name="radius">Its radius.</param>
    public static void DrawCircle(this ICanvas target, float centerX, float centerY, float radius)
    {
        target.DrawEllipse(centerX - radius, centerY - radius, 2 * radius, 2 * radius);
    }

    /// <summary>Draws the outline of a circle.</summary>
    /// <param name="target">The canvas.</param>
    /// <param name="center">Its middle.</param>
    /// <param name="radius">Its radius.</param>
    public static void DrawCircle(this ICanvas target, PointF center, float radius)
    {
        target.DrawCircle(center.X, center.Y, radius);
    }

    /// <summary>Fills a circle.</summary>
    /// <param name="target">The canvas.</param>
    /// <param name="centerX">How far to the right its middle is.</param>
    /// <param name="centerY">How far down its middle is.</param>
    /// <param name="radius">Its radius.</param>
    public static void FillCircle(this ICanvas target, float centerX, float centerY, float radius)
    {
        target.FillEllipse(centerX - radius, centerY - radius, 2 * radius, 2 * radius);
    }

    /// <summary>Fills a circle.</summary>
    /// <param name="target">The canvas.</param>
    /// <param name="center">Its middle.</param>
    /// <param name="radius">Its radius.</param>
    public static void FillCircle(this ICanvas target, PointF center, float radius)
    {
        target.FillCircle(center.X, center.Y, radius);
    }

    /// <summary>Draws a text in a rectangle, with new lines where it is too long for one.</summary>
    /// <param name="target">The canvas.</param>
    /// <param name="value">The text.</param>
    /// <param name="bounds">The rectangle.</param>
    /// <param name="horizontalAlignment">Where the lines are in the rectangle.</param>
    /// <param name="verticalAlignment">Where the text is in the rectangle.</param>
    public static void DrawString(
        this ICanvas target,
        string value,
        RectF bounds,
        HorizontalAlignment horizontalAlignment,
        VerticalAlignment verticalAlignment)
    {
        target.DrawString(value, bounds.X, bounds.Y, bounds.Width, bounds.Height, horizontalAlignment, verticalAlignment);
    }
}
