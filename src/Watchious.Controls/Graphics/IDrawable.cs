namespace Watchious.Controls.Graphics;

/// <summary>Draws the picture of a GraphicsView.</summary>
public interface IDrawable
{
    /// <summary>
    /// Draws the whole picture. It runs each time the page is drawn, and after GraphicsView.Invalidate, so it should only read what it needs.
    /// </summary>
    /// <param name="canvas">What to draw on.</param>
    /// <param name="dirtyRect">The size of the picture: the GraphicsView's WidthRequest and HeightRequest. Its top left is at 0, 0.</param>
    void Draw(ICanvas canvas, RectF dirtyRect);
}
