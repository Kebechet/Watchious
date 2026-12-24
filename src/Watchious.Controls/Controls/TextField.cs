using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// Text input: on watchOS SwiftUI's TextField, which opens the system's dictation, Scribble and keyboard input; on
// Wear OS a text field that brings up the system keyboard.
// <TextField Placeholder="Name" @bind-Text="name" />
public sealed class TextField : View
{
    [Parameter]
    public string? Placeholder { get; set; }

    [Parameter]
    public string? Text { get; set; }

    [Parameter]
    public EventCallback<string> TextChanged { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(TextField));
        builder.AddAttribute(1, nameof(Placeholder), Placeholder);
        builder.AddAttribute(2, nameof(Text), Text ?? "");
        builder.AddAttribute(3, "onchanged", EventCallback.Factory.Create<NativeEventArgs>(this, OnNativeChangedAsync));
        AddViewAttributes(builder);
        AddTextColor(builder);
        builder.CloseElement();
    }

    // The page decides, as with Toggle: a page that refuses the new text gets its own shown again.
    private Task OnNativeChangedAsync(NativeEventArgs args)
    {
        return TextChanged.InvokeAsync(args.Value ?? "");
    }
}
