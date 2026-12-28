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
    // After any number of attributes.
    private const int PartsSequence = 1_000_000;

    /// <summary>The name under which the app registered its view on each platform.</summary>
    protected abstract string ViewName { get; }

    /// <summary>
    /// Whether the view takes the whole screen, under the time and the page's ToolbarItems, where it is the only control of its page or tab
    /// and has no size, margin or options of its own. Elsewhere it has its place like any view.
    /// </summary>
    protected virtual bool FillsScreen => false;

    /// <summary>
    /// The parts of the view, each a NativePart, such as the pins on a map: usually the control's ChildContent. The native view reads them
    /// and draws them itself.
    /// </summary>
    protected virtual RenderFragment? Parts => null;

    private bool HasOwnPlace => HorizontalOptions is not null || VerticalOptions is not null || Margin != default
        || WidthRequest is not null || HeightRequest is not null || MinimumWidthRequest is not null || MinimumHeightRequest is not null;

    /// <summary>Sends the control's parameters to the native view. Runs at each render.</summary>
    /// <param name="attributes">Takes the values and the events.</param>
    protected abstract void AddNativeAttributes(NativeViewAttributes attributes);

    /// <inheritdoc />
    protected sealed override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(NativeView));
        builder.AddAttribute(1, nameof(ViewName), ViewName);
        builder.AddAttribute(2, nameof(FillsScreen), FillsScreen && !HasOwnPlace ? ProtocolValue.Of(true) : null);
        AddViewAttributes(builder);
        AddNativeAttributes(new NativeViewAttributes(this, builder, ContentSequence));
        builder.AddContent(PartsSequence, Parts);
        builder.CloseElement();
    }
}
