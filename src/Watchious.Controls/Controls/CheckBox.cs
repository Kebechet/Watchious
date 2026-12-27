using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>A row that the user checks or unchecks, such as one of the days of an alarm.</summary>
/// <remarks>
/// For one of several options there is RadioButton, and for a setting that takes effect at once Toggle. An Apple Watch has no box: there the
/// row has a checkmark, or nothing.
/// </remarks>
public sealed class CheckBox : View
{
    /// <summary>What is checked: "Monday".</summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>Whether it is checked.</summary>
    [Parameter]
    public bool IsChecked { get; set; }

    /// <summary>The user checked or unchecked it. @bind-IsChecked uses it.</summary>
    [Parameter]
    public EventCallback<bool> IsCheckedChanged { get; set; }

    /// <summary>
    /// The user tapped the text, which then doesn't check anything: the row has two parts, such as an alarm to open and a box to turn it on.
    /// </summary>
    [Parameter]
    public EventCallback OnClick { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(CheckBox));
        builder.AddAttribute(1, nameof(Text), Text);
        builder.AddAttribute(2, nameof(IsChecked), ProtocolValue.Of(IsChecked));
        builder.AddAttribute(3, "ontoggled", EventCallback.Factory.Create<NativeEventArgs>(this, OnNativeToggledAsync));
        builder.AddAttribute(4, "onclick", OnClick);
        AddViewAttributes(builder);
        AddTextColor(builder);
        builder.CloseElement();
    }

    // The page decides, as with a Toggle.
    private Task OnNativeToggledAsync(NativeEventArgs args)
    {
        return IsCheckedChanged.InvokeAsync(ProtocolValue.ToBool(args.Value));
    }
}
