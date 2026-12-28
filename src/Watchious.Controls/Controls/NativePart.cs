using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>
/// The base of a part of a NativeView, such as a pin on a map. It shows nothing by itself: the native view that it is in reads it.
/// </summary>
[Experimental("WATCHIOUS032", UrlFormat = "https://github.com/Kebechet/Watchious/blob/main/docs/troubleshooting.md#watchious032")]
public abstract class NativePart : ComponentBase
{
    /// <summary>What the native view knows the part by.</summary>
    protected abstract string PartName { get; }

    /// <summary>Sends the part's parameters to the native view. Runs at each render.</summary>
    /// <param name="attributes">Takes the values and the events.</param>
    protected abstract void AddNativeAttributes(NativeViewAttributes attributes);

    /// <inheritdoc />
    protected sealed override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(NativePart));
        builder.AddAttribute(1, nameof(PartName), PartName);
        AddNativeAttributes(new NativeViewAttributes(this, builder, firstSequence: 2));
        builder.CloseElement();
    }
}
