using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

// Top-level namespace, so markup that says <Apple.NowPlayingView> works in every app.
namespace Apple;

/// <summary>The Apple Watch's own controls for what plays now: from this app, from another one, or from the iPhone.</summary>
/// <remarks>
/// It fills the screen, so it is all there is on its page or its Tab, as Apple asks for. The watch chooses what it shows, and the crown
/// turns the volume. watchOS only: Wear OS has such controls outside of the app and shows nothing here.
/// </remarks>
public sealed class NowPlayingView : ComponentBase
{
    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "Apple.NowPlayingView");
        builder.CloseElement();
    }
}
