using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>
/// RadioButtons of which the user chooses one, such as the units of a distance. For more than about five options a Picker takes less room.
/// </summary>
/// <remarks>
/// Not a View: its RadioButtons are rows of the List or controls of the stack that it is in, and other controls may be between them.
/// </remarks>
/// <typeparam name="TValue">What the options stand for, such as an enum.</typeparam>
public sealed class RadioButtonGroup<TValue> : ComponentBase, IRadioButtonGroup
{
    /// <summary>The Value of the chosen RadioButton. With one that none of them has, none is chosen.</summary>
    [Parameter]
    public TValue? SelectedValue { get; set; }

    /// <summary>The user chose another option. @bind-SelectedValue uses it.</summary>
    [Parameter]
    public EventCallback<TValue> SelectedValueChanged { get; set; }

    /// <summary>The RadioButtons.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    bool IRadioButtonGroup.IsSelected(RadioButton button)
    {
        return EqualityComparer<TValue?>.Default.Equals(ValueOf(button), SelectedValue);
    }

    // The page decides: SelectedValue stays until it hands over the new one.
    Task IRadioButtonGroup.SelectAsync(RadioButton button)
    {
        return ((IRadioButtonGroup)this).IsSelected(button) ? Task.CompletedTask : SelectedValueChanged.InvokeAsync(ValueOf(button));
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        // Not fixed, so that each of the buttons is drawn anew with the group.
        builder.OpenComponent<CascadingValue<IRadioButtonGroup>>(0);
        builder.AddComponentParameter(1, nameof(CascadingValue<IRadioButtonGroup>.Value), this);
        builder.AddComponentParameter(2, nameof(CascadingValue<IRadioButtonGroup>.ChildContent), ChildContent);
        builder.CloseComponent();
    }

    private static TValue? ValueOf(RadioButton button)
    {
        if (button.Value is TValue || (button.Value is null && default(TValue) is null))
        {
            return (TValue?)button.Value;
        }

        var actual = button.Value is null ? "missing" : $"of the type {button.Value.GetType()}";
        throw new InvalidOperationException($"""The Value of the RadioButton "{button.Text}" is {actual}, but the SelectedValue of its group is of the type {typeof(TValue)}.""");
    }
}

internal interface IRadioButtonGroup
{
    bool IsSelected(RadioButton button);

    Task SelectAsync(RadioButton button);
}
