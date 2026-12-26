using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>A switch: on or off.</summary>
public sealed class Toggle : View
{
    /// <summary>The label of the switch.</summary>
    /// <remarks>
    /// Unlike SwiftUI's Toggle, the label is a parameter rather than content: both native toggles (SwiftUI Toggle, Wear OS
    /// SwitchButton) carry their own label, which looks native and is read together with the toggle by VoiceOver and TalkBack.
    /// </remarks>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>Whether the switch is on.</summary>
    [Parameter]
    public bool IsOn { get; set; }

    /// <summary>The user turned the switch. @bind-IsOn uses it.</summary>
    [Parameter]
    public EventCallback<bool> IsOnChanged { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(Toggle));
        builder.AddAttribute(1, nameof(Text), Text);
        builder.AddAttribute(2, nameof(IsOn), ProtocolValue.Of(IsOn));
        builder.AddAttribute(3, "ontoggled", EventCallback.Factory.Create<NativeEventArgs>(this, OnNativeToggledAsync));
        AddViewAttributes(builder);
        AddTextColor(builder);
        builder.CloseElement();
    }

    // The page decides: with @bind-IsOn it takes the new value, and a page that refuses it (because what the toggle
    // starts failed) keeps the toggle as it was. Setting IsOn here would stick, as Blazor doesn't hand the page's
    // unchanged value back to the toggle.
    private Task OnNativeToggledAsync(NativeEventArgs args)
    {
        return IsOnChanged.InvokeAsync(ProtocolValue.ToBool(args.Value));
    }
}
