using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// The base of a control that an app or a package draws itself, with a SwiftUI view and a composable that both hosts know under the same
// name (WatchiousNativeViews in Swift and Kotlin).
[Experimental("WATCHIOUS032", UrlFormat = "https://github.com/Kebechet/Watchious/blob/main/docs/troubleshooting.md#watchious032")]
public abstract class NativeView : View
{
    protected abstract string ViewName { get; }

    // Runs at each render.
    protected abstract void AddNativeAttributes(NativeViewAttributes attributes);

    protected sealed override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(NativeView));
        builder.AddAttribute(1, nameof(ViewName), ViewName);
        AddViewAttributes(builder);
        AddNativeAttributes(new NativeViewAttributes(this, builder, ContentSequence));
        builder.CloseElement();
    }
}
