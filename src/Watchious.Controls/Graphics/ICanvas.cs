using System.Numerics;

namespace Watchious.Controls.Graphics;

/// <summary>What an IDrawable draws on, with the names and the meaning of MAUI's ICanvas. What is drawn later covers what is there.</summary>
/// <remarks>
/// It starts with white lines of 1, a white fill and white texts of 12, as most watch pages are black (MAUI's lines and texts are black).
/// The names that start with Draw make an outline, those with Fill a filled form.
/// </remarks>
public interface ICanvas
{
    /// <summary>The color of lines and outlines.</summary>
    Color StrokeColor { set; }

    /// <summary>How wide lines and outlines are.</summary>
    float StrokeSize { set; }

    /// <summary>
    /// Makes lines dashed ones: the lengths of a dash, a gap, the next dash and so on, each a multiple of StrokeSize. Null for a whole line.
    /// </summary>
    float[]? StrokeDashPattern { set; }

    /// <summary>How far into the StrokeDashPattern a line starts, as a multiple of StrokeSize.</summary>
    float StrokeDashOffset { set; }

    /// <summary>How the ends of a line look.</summary>
    LineCap StrokeLineCap { set; }

    /// <summary>How the corners of an outline look.</summary>
    LineJoin StrokeLineJoin { set; }

    /// <summary>How far a Miter corner reaches at most, as a multiple of StrokeSize, before it is cut off. 10 from the start.</summary>
    float MiterLimit { set; }

    /// <summary>What forms are filled with. It takes the place of the brush of SetFillPaint.</summary>
    Color FillColor { set; }

    /// <summary>The color of texts.</summary>
    Color FontColor { set; }

    /// <summary>The size of texts, which doesn't follow the watch's text size.</summary>
    float FontSize { set; }

    /// <summary>The font of texts.</summary>
    Font Font { set; }

    /// <summary>How solid everything drawn from now on is, from 0 to 1.</summary>
    float Alpha { set; }

    /// <summary>Fills forms with a gradient.</summary>
    /// <param name="paint">A LinearGradientBrush, a RadialGradientBrush, or a color.</param>
    /// <param name="rectangle">What the gradient's points are relative to: from 0, 0 at its top left to 1, 1 at its bottom right.</param>
    void SetFillPaint(Brush paint, RectF rectangle);

    /// <summary>Draws a straight line.</summary>
    /// <param name="x1">How far to the right it starts.</param>
    /// <param name="y1">How far down it starts.</param>
    /// <param name="x2">How far to the right it ends.</param>
    /// <param name="y2">How far down it ends.</param>
    void DrawLine(float x1, float y1, float x2, float y2);

    /// <summary>Draws the outline of a rectangle.</summary>
    /// <param name="x">Its left end.</param>
    /// <param name="y">Its top end.</param>
    /// <param name="width">How wide it is.</param>
    /// <param name="height">How high it is.</param>
    void DrawRectangle(float x, float y, float width, float height);

    /// <summary>Fills a rectangle.</summary>
    /// <param name="x">Its left end.</param>
    /// <param name="y">Its top end.</param>
    /// <param name="width">How wide it is.</param>
    /// <param name="height">How high it is.</param>
    void FillRectangle(float x, float y, float width, float height);

    /// <summary>Draws the outline of a rectangle with round corners.</summary>
    /// <param name="x">Its left end.</param>
    /// <param name="y">Its top end.</param>
    /// <param name="width">How wide it is.</param>
    /// <param name="height">How high it is.</param>
    /// <param name="cornerRadius">The radius of its corners.</param>
    void DrawRoundedRectangle(float x, float y, float width, float height, float cornerRadius);

    /// <summary>Fills a rectangle with round corners.</summary>
    /// <param name="x">Its left end.</param>
    /// <param name="y">Its top end.</param>
    /// <param name="width">How wide it is.</param>
    /// <param name="height">How high it is.</param>
    /// <param name="cornerRadius">The radius of its corners.</param>
    void FillRoundedRectangle(float x, float y, float width, float height, float cornerRadius);

    /// <summary>Draws the outline of an ellipse.</summary>
    /// <param name="x">Its left end.</param>
    /// <param name="y">Its top end.</param>
    /// <param name="width">How wide it is.</param>
    /// <param name="height">How high it is.</param>
    void DrawEllipse(float x, float y, float width, float height);

    /// <summary>Fills an ellipse.</summary>
    /// <param name="x">Its left end.</param>
    /// <param name="y">Its top end.</param>
    /// <param name="width">How wide it is.</param>
    /// <param name="height">How high it is.</param>
    void FillEllipse(float x, float y, float width, float height);

    /// <summary>Draws a part of an ellipse's outline.</summary>
    /// <remarks>
    /// The angles are MAUI's, not those of a clock's hand and of the Arc shape: 0 is at three o'clock and 90 at twelve. From twelve o'clock
    /// clockwise, a part of a ring is DrawArc(x, y, width, height, 90, 90 - 360 * part, clockwise: true, closed: false).
    /// </remarks>
    /// <param name="x">The ellipse's left end.</param>
    /// <param name="y">The ellipse's top end.</param>
    /// <param name="width">How wide the ellipse is.</param>
    /// <param name="height">How high the ellipse is.</param>
    /// <param name="startAngle">Where it starts, in degrees counterclockwise from three o'clock.</param>
    /// <param name="endAngle">Where it ends, in degrees counterclockwise from three o'clock.</param>
    /// <param name="clockwise">Whether it goes clockwise from the start to the end.</param>
    /// <param name="closed">Whether a straight line goes back to its start.</param>
    void DrawArc(float x, float y, float width, float height, float startAngle, float endAngle, bool clockwise, bool closed);

    /// <summary>Fills the area between a part of an ellipse's outline and the straight line from its end to its start.</summary>
    /// <param name="x">The ellipse's left end.</param>
    /// <param name="y">The ellipse's top end.</param>
    /// <param name="width">How wide the ellipse is.</param>
    /// <param name="height">How high the ellipse is.</param>
    /// <param name="startAngle">Where it starts, in degrees counterclockwise from three o'clock.</param>
    /// <param name="endAngle">Where it ends, in degrees counterclockwise from three o'clock.</param>
    /// <param name="clockwise">Whether it goes clockwise from the start to the end.</param>
    void FillArc(float x, float y, float width, float height, float startAngle, float endAngle, bool clockwise);

    /// <summary>Draws the outline of any form.</summary>
    /// <param name="path">The form.</param>
    void DrawPath(PathF path);

    /// <summary>Fills any form.</summary>
    /// <param name="path">The form.</param>
    /// <param name="windingMode">What is inside, for a form that crosses itself.</param>
    void FillPath(PathF path, WindingMode windingMode = WindingMode.NonZero);

    /// <summary>Draws a line of text.</summary>
    /// <param name="value">The text. A line break in it is a space here.</param>
    /// <param name="x">Its left end, its middle or its right end, as the horizontalAlignment says.</param>
    /// <param name="y">How far down the line is that its letters stand on.</param>
    /// <param name="horizontalAlignment">Which part of the text is at x.</param>
    void DrawString(string value, float x, float y, HorizontalAlignment horizontalAlignment);

    /// <summary>Draws a text in a rectangle, with new lines where it is too long for one.</summary>
    /// <param name="value">The text.</param>
    /// <param name="x">The rectangle's left end.</param>
    /// <param name="y">The rectangle's top end.</param>
    /// <param name="width">How wide the rectangle is.</param>
    /// <param name="height">How high the rectangle is.</param>
    /// <param name="horizontalAlignment">Where the lines are in the rectangle.</param>
    /// <param name="verticalAlignment">Where the text is in the rectangle.</param>
    void DrawString(
        string value,
        float x,
        float y,
        float width,
        float height,
        HorizontalAlignment horizontalAlignment,
        VerticalAlignment verticalAlignment);

    /// <summary>Shows only what is in a rectangle of everything drawn from now on, until RestoreState.</summary>
    /// <param name="x">Its left end.</param>
    /// <param name="y">Its top end.</param>
    /// <param name="width">How wide it is.</param>
    /// <param name="height">How high it is.</param>
    void ClipRectangle(float x, float y, float width, float height);

    /// <summary>Shows only what is in a form of everything drawn from now on, until RestoreState.</summary>
    /// <param name="path">The form.</param>
    /// <param name="windingMode">What is inside, for a form that crosses itself.</param>
    void ClipPath(PathF path, WindingMode windingMode = WindingMode.NonZero);

    /// <summary>Turns everything drawn from now on around the top left, until RestoreState.</summary>
    /// <param name="degrees">How far, clockwise.</param>
    void Rotate(float degrees);

    /// <summary>Turns everything drawn from now on around a point, until RestoreState.</summary>
    /// <param name="degrees">How far, clockwise.</param>
    /// <param name="x">How far to the right the point is.</param>
    /// <param name="y">How far down the point is.</param>
    void Rotate(float degrees, float x, float y);

    /// <summary>Makes everything drawn from now on larger or smaller, from the top left, until RestoreState.</summary>
    /// <param name="sx">How many times as wide.</param>
    /// <param name="sy">How many times as high.</param>
    void Scale(float sx, float sy);

    /// <summary>Moves everything drawn from now on, until RestoreState.</summary>
    /// <param name="tx">How far to the right.</param>
    /// <param name="ty">How far down.</param>
    void Translate(float tx, float ty);

    /// <summary>Changes the place of everything drawn from now on by a matrix, until RestoreState.</summary>
    /// <param name="transform">What each point is multiplied by, before what is set already.</param>
    void ConcatenateTransform(Matrix3x2 transform);

    /// <summary>Remembers the colors, the font, the clip and the turns and moves of now for RestoreState.</summary>
    void SaveState();

    /// <summary>Goes back to what the last SaveState remembered.</summary>
    /// <returns>False when there is none left.</returns>
    bool RestoreState();
}
