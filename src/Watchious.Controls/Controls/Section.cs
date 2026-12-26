using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

/// <summary>
/// Rows of a List that belong together, under a header and above a footer: SwiftUI's Section on watchOS, and on Wear OS
/// Material's list headers between the rows.
/// </summary>
/// <remarks>
/// Not a View, as its rows are the List's own. Outside a List it is a column of the same.
/// </remarks>
public sealed class Section : ComponentBase
{
    /// <summary>The text above the rows.</summary>
    [Parameter]
    public string? Header { get; set; }

    /// <summary>Controls side by side, instead of Header. A Label without a Style has the header's.</summary>
    [Parameter]
    public RenderFragment? HeaderContent { get; set; }

    /// <summary>The text below the rows.</summary>
    [Parameter]
    public string? Footer { get; set; }

    /// <summary>Controls side by side, instead of Footer. A Label without a Style has the footer's.</summary>
    [Parameter]
    public RenderFragment? FooterContent { get; set; }

    /// <summary>
    /// Without it the section and its rows are gone from the screen. Unlike with @if, the components in it stay, with their
    /// fields.
    /// </summary>
    [Parameter]
    public bool IsVisible { get; set; } = true;

    /// <summary>Whether the rows can be used. The controls of a disabled section are disabled too.</summary>
    [Parameter]
    public bool IsEnabled { get; set; } = true;

    /// <summary>The rows: each control is one.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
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
