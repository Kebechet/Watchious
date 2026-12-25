using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// What a control that the user writes in has, under the names of MAUI's InputView.
public abstract class TextInput : View
{
    private protected TextInput()
    {
    }

    [Parameter]
    public string? Placeholder { get; set; }

    [Parameter]
    public string? Text { get; set; }

    [Parameter]
    public EventCallback<string> TextChanged { get; set; }

    // The user is done: "Done" on an Apple Watch, the keyboard's ✓ on Wear OS. The bound Text is the new one by then.
    [Parameter]
    public EventCallback Completed { get; set; }

    [Parameter]
    public Keyboard Keyboard { get; set; }

    // Counted as string.Length does. What the user writes beyond it is cut off, but not a Text that the page sets.
    [Parameter]
    public int MaxLength { get; set; } = int.MaxValue;

    // Looks as usual, but doesn't open the keyboard. One with IsEnabled="false" is dimmed too.
    [Parameter]
    public bool IsReadOnly { get; set; }

    private protected void AddInputAttributes(RenderTreeBuilder builder)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(MaxLength);
        builder.AddAttribute(1, nameof(Placeholder), Placeholder);
        builder.AddAttribute(2, nameof(Text), Text ?? "");
        builder.AddAttribute(3, "onchanged", EventCallback.Factory.Create<NativeEventArgs>(this, OnNativeChangedAsync));
        builder.AddAttribute(4, "oncompleted", Completed);
        builder.AddAttribute(5, nameof(Keyboard), Keyboard == Keyboard.Default ? null : Keyboard.ToString());
        builder.AddAttribute(6, nameof(MaxLength), MaxLength == int.MaxValue ? null : ProtocolValue.Of(MaxLength));
        builder.AddAttribute(7, nameof(IsReadOnly), IsReadOnly ? ProtocolValue.Of(true) : null);
    }

    // The page decides, as with Toggle: a page that refuses the new text gets its own shown again.
    private Task OnNativeChangedAsync(NativeEventArgs args)
    {
        return TextChanged.InvokeAsync(args.Value ?? "");
    }
}
