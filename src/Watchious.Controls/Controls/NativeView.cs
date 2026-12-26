using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>
/// The base of a control that an app or a package draws itself, with a SwiftUI view and a composable that both hosts know under
/// the same name (WatchiousNativeViews in Swift and Kotlin).
/// </summary>
[Experimental("WATCHIOUS032", UrlFormat = "https://github.com/Kebechet/Watchious/blob/main/docs/troubleshooting.md#watchious032")]
public abstract class NativeView : View
{
    /// <summary>The name under which the app registered its view on each platform.</summary>
    protected abstract string ViewName { get; }

    /// <summary>Sends the control's parameters to the native view. Runs at each render.</summary>
    /// <param name="attributes">Takes the values and the events.</param>
    protected abstract void AddNativeAttributes(NativeViewAttributes attributes);

    /// <inheritdoc />
    protected sealed override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(NativeView));
        builder.AddAttribute(1, nameof(ViewName), ViewName);
        AddViewAttributes(builder);
        AddNativeAttributes(new NativeViewAttributes(this, builder, ContentSequence));
        builder.CloseElement();
    }
}
