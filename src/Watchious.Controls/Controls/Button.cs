using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

public sealed class Button : TextControl
{
    [Parameter]
    public string? Text { get; set; }

    [Parameter]
    public EventCallback OnClick { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(Button));
        builder.AddAttribute(1, nameof(Text), Text);
        builder.AddAttribute(2, "onclick", OnClick);
        AddViewAttributes(builder);
        AddTextAttributes(builder);
        builder.CloseElement();
    }
}
