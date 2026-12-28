using Microsoft.AspNetCore.Components;
using Watchious.Controls;

namespace Watchious.Core.Tests.Pages;

// Both hosts' tests draw a "Meter" for it, and have no other native view.
public sealed class GoldenNativeView : NativeView
{
    [Parameter]
    public string Name { get; set; } = "Meter";

    [Parameter]
    public string? Text { get; set; }

    [Parameter]
    public double Level { get; set; }

    [Parameter]
    public bool IsBold { get; set; }

    [Parameter]
    public Color? BarColor { get; set; }

    [Parameter]
    public bool IsLarge { get; set; }

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    [Parameter]
    public EventCallback<NativeEventArgs> OnChanged { get; set; }

    protected override string ViewName => Name;

    protected override bool FillsScreen => IsLarge;

    protected override RenderFragment? Parts => ChildContent;

    protected override void AddNativeAttributes(NativeViewAttributes attributes)
    {
        attributes.Add(nameof(Text), Text);
        attributes.Add(nameof(Level), Level);
        attributes.Add(nameof(IsBold), IsBold);
        attributes.Add(nameof(BarColor), BarColor);
        attributes.AddEvent("changed", OnChanged);
    }
}
