using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>
/// Free space: it takes the free space of an HStack or a VStack, or of a page that doesn't scroll, and so pushes what is beside
/// it apart. SwiftUI's Spacer.
/// </summary>
/// <remarks>
/// Several share it equally. The stack then takes all the space it can get. Where there is no end to the space, as in the
/// height of what scrolls, it is as long as its MinLength.
/// </remarks>
public sealed class Spacer : ComponentBase
{
    /// <summary>How much space there is at least. 0 by default.</summary>
    [Parameter]
    public double MinLength { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(Spacer));
        builder.AddAttribute(1, nameof(MinLength), MinLength == 0 ? null : ProtocolValue.OfSize(MinLength));
        builder.CloseElement();
    }
}
