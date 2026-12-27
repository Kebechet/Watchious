using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>What the controls have in common that the crown turns while they have the focus.</summary>
public abstract class FocusableView : View
{
    // As the watch told it last, or the page changed it since.
    private bool _isFocused;
    private bool _givenIsFocused;

    private protected FocusableView()
    {
    }

    /// <summary>Whether the crown turns this control, and not the page or another control.</summary>
    /// <remarks>
    /// With true it does so as the page opens, without a touch before. The user can take the crown elsewhere with a touch, which
    /// @bind-IsFocused tells. A change of it gives this control the crown, or takes it away. Only one control has it.
    /// </remarks>
    [Parameter]
    public bool IsFocused { get; set; }

    /// <summary>The control got the crown or lost it. @bind-IsFocused uses it.</summary>
    [Parameter]
    public EventCallback<bool> IsFocusedChanged { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // Only a change: otherwise each render of a page without @bind- would take the crown back from where the user has it.
        if (IsFocused != _givenIsFocused)
        {
            _givenIsFocused = IsFocused;
            _isFocused = IsFocused;
        }
    }

    // Two of them.
    private protected void AddFocusAttributes(RenderTreeBuilder builder, int sequence)
    {
        builder.AddAttribute(sequence, nameof(IsFocused), _isFocused ? ProtocolValue.Of(true) : null);
        builder.AddAttribute(sequence + 1, "onfocuschanged", EventCallback.Factory.Create<NativeEventArgs>(this, OnNativeFocusChangedAsync));
    }

    private Task OnNativeFocusChangedAsync(NativeEventArgs args)
    {
        var isFocused = ProtocolValue.ToBool(args.Value);
        if (isFocused == _isFocused)
        {
            return Task.CompletedTask;
        }

        _isFocused = isFocused;
        return IsFocusedChanged.InvokeAsync(isFocused);
    }
}
