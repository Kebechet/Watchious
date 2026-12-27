using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>Several wheels beside each other, for a value of two or three parts.</summary>
/// <remarks>
/// The crown turns the one that was touched last. Between the wheels there can be a text.
/// <code>
/// &lt;PickerGroup&gt;
///     &lt;Picker Text="Reps" Items="@reps" @bind-SelectedIndex="selectedReps" /&gt;
///     &lt;Label&gt;×&lt;/Label&gt;
///     &lt;Picker Text="kg" Items="@weights" @bind-SelectedIndex="selectedWeight" /&gt;
/// &lt;/PickerGroup&gt;
/// </code>
/// </remarks>
public sealed class PickerGroup : View
{
    /// <summary>The Pickers, from the start to the end. They are wheels, whatever their Style is.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(PickerGroup));
        AddViewAttributes(builder);
        builder.AddContent(ContentSequence, ChildContent);
        builder.CloseElement();
    }
}
