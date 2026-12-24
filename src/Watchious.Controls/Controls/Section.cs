using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// Rows of a List that belong together, under a header and above a footer: SwiftUI's Section on watchOS, and on Wear OS Material's
// list headers between the rows. Not a View, as its rows are the List's own. Outside a List it is a column of the same.
public sealed class Section : ComponentBase
{
    [Parameter]
    public string? Header { get; set; }

    // Controls side by side, instead of Header. A Label without a Style has the header's.
    [Parameter]
    public RenderFragment? HeaderContent { get; set; }

    [Parameter]
    public string? Footer { get; set; }

    // Controls side by side, instead of Footer. A Label without a Style has the footer's.
    [Parameter]
    public RenderFragment? FooterContent { get; set; }

    [Parameter]
    public bool IsVisible { get; set; } = true;

    // The controls of a disabled section are disabled too.
    [Parameter]
    public bool IsEnabled { get; set; } = true;

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(Section));
        builder.AddAttribute(1, nameof(IsVisible), ProtocolValue.UnlessTrue(IsVisible));
        builder.AddAttribute(2, nameof(IsEnabled), ProtocolValue.UnlessTrue(IsEnabled));
        if (HeaderContent is not null || !string.IsNullOrWhiteSpace(Header))
        {
            builder.OpenElement(3, "SectionHeader");
            AddTextOrContent(builder, Header, HeaderContent);
            builder.CloseElement();
        }

        builder.AddContent(4, ChildContent);
        if (FooterContent is not null || !string.IsNullOrWhiteSpace(Footer))
        {
            builder.OpenElement(5, "SectionFooter");
            AddTextOrContent(builder, Footer, FooterContent);
            builder.CloseElement();
        }

        builder.CloseElement();
    }

    private static void AddTextOrContent(RenderTreeBuilder builder, string? text, RenderFragment? content)
    {
        if (content is null)
        {
            builder.AddContent(6, text);
        }
        else
        {
            builder.AddContent(7, content);
        }
    }
}
