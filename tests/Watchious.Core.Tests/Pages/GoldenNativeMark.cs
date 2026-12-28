using Microsoft.AspNetCore.Components;
using Watchious.Controls;

namespace Watchious.Core.Tests.Pages;

// On the bar of a GoldenNativeView.
public sealed class GoldenNativeMark : NativePart
{
    [Parameter]
    public double Position { get; set; }

    [Parameter]
    public Color? MarkColor { get; set; }

    [Parameter]
    public string? Label { get; set; }

    [Parameter]
    public EventCallback<NativeEventArgs> OnChosen { get; set; }

    protected override string PartName => "Mark";

    protected override void AddNativeAttributes(NativeViewAttributes attributes)
    {
        attributes.Add(nameof(Position), Position);
        attributes.Add(nameof(MarkColor), MarkColor);
        attributes.Add(nameof(Label), Label);
        attributes.AddEvent("chosen", OnChosen);
    }
}
