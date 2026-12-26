using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>What a control that the user writes in has, under the names of MAUI's InputView.</summary>
public abstract class TextInput : View
{
    private protected TextInput()
    {
    }

    /// <summary>The text in an empty field, such as "Name".</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>What the user typed.</summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>The user typed something. @bind-Text uses it.</summary>
    [Parameter]
    public EventCallback<string> TextChanged { get; set; }

    /// <summary>
    /// The user is done: "Done" on an Apple Watch, the keyboard's ✓ on Wear OS. The bound Text is the new one by then.
    /// </summary>
    [Parameter]
    public EventCallback Completed { get; set; }

    /// <summary>What the text is for, so that the watch can offer the keys for it.</summary>
    [Parameter]
    public Keyboard Keyboard { get; set; }

    /// <summary>
    /// How long the text may be, counted as string.Length does. What the user writes beyond it is cut off, but not a Text that
    /// the page sets.
    /// </summary>
    [Parameter]
    public int MaxLength { get; set; } = int.MaxValue;

    /// <summary>
    /// Whether the text can only be read. Looks as usual, but doesn't open the keyboard. One with IsEnabled="false" is dimmed
    /// too.
    /// </summary>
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
