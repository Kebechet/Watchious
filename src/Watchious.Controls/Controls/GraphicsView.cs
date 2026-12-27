using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Watchious.Controls.Graphics;

namespace Watchious.Controls;

/// <summary>A picture that C# draws of lines, forms and texts, such as a dial, a compass or a small game.</summary>
/// <remarks>
/// The drawing is as large as the WidthRequest and the HeightRequest say, 100 without them, and gets smaller or larger as a whole where the
/// control has another size. The page's C# gives it its content:
/// <code>
/// &lt;GraphicsView Drawable="@(new Dial(hour))" WidthRequest="120" HeightRequest="120" Description="Ten o'clock" /&gt;
/// </code>
/// </remarks>
public class GraphicsView : View
{
    private const double DefaultSize = 100;

    /// <summary>What draws the picture. It draws it again each time the page is drawn, and after Invalidate.</summary>
    [Parameter, EditorRequired]
    public IDrawable? Drawable { get; set; }

    /// <summary>Draws the picture again, when something else than the page has changed what the Drawable shows. Any thread can call it.</summary>
    public void Invalidate()
    {
        _ = InvokeAsync(StateHasChanged);
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(GraphicsView));
        builder.AddAttribute(1, "Drawing", RecordingCanvas.Record(Drawable, WidthRequest ?? DefaultSize, HeightRequest ?? DefaultSize));
        AddViewAttributes(builder);
        builder.CloseElement();
    }
}
