using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>One of the options of a RadioButtonGroup, as a row.</summary>
/// <remarks>On an Apple Watch the chosen one has a checkmark.</remarks>
public sealed class RadioButton : View
{
    /// <summary>The option's name: "Miles".</summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>What the group's SelectedValue is when the user chooses this one. Of the same type as that.</summary>
    [Parameter]
    [EditorRequired]
    public object? Value { get; set; }

    /// <summary>
    /// The user tapped the text, which then doesn't choose the option: the row has two parts, such as a playlist to open and a circle to
    /// play it during the run.
    /// </summary>
    [Parameter]
    public EventCallback OnClick { get; set; }

    [CascadingParameter]
    private IRadioButtonGroup? Group { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (Group is null)
        {
            throw new InvalidOperationException($"""The RadioButton "{Text}" is in no RadioButtonGroup.""");
        }

        builder.OpenElement(0, nameof(RadioButton));
        builder.AddAttribute(1, nameof(Text), Text);
        builder.AddAttribute(2, "IsChecked", ProtocolValue.Of(Group.IsSelected(this)));
        builder.AddAttribute(3, "ontoggled", EventCallback.Factory.Create<NativeEventArgs>(this, SelectAsync));
        builder.AddAttribute(4, "onclick", OnClick);
        AddViewAttributes(builder);
        AddTextColor(builder);
        builder.CloseElement();
    }

    private Task SelectAsync()
    {
        return Group!.SelectAsync(this);
    }
}
