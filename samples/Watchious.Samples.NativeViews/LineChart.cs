using System.Globalization;
using Microsoft.AspNetCore.Components;
using Watchious.Controls;

namespace Watchious.Samples.NativeViews;

// LineChart.swift and LineChart.kt draw it.
public sealed class LineChart : NativeView
{
    [Parameter]
    [EditorRequired]
    public IReadOnlyList<double> Values { get; set; } = [];

    // Without one it is the theme's.
    [Parameter]
    public Color? LineColor { get; set; }

    // The value that the user touched last.
    [Parameter]
    public int? SelectedIndex { get; set; }

    [Parameter]
    public EventCallback<int?> SelectedIndexChanged { get; set; }

    protected override string ViewName => "LineChart";

    protected override void AddNativeAttributes(NativeViewAttributes attributes)
    {
        attributes.Add(nameof(Values), string.Join(' ', Values.Select(value => value.ToString(CultureInfo.InvariantCulture))));
        attributes.Add(nameof(LineColor), LineColor ?? ThemeColors.Primary);
        attributes.Add(nameof(SelectedIndex), SelectedIndex);
        attributes.AddEvent("selected", args => SelectAsync(args.Value));
    }

    private Task SelectAsync(string? index)
    {
        return int.TryParse(index, CultureInfo.InvariantCulture, out var selected) ? SelectedIndexChanged.InvokeAsync(selected) : Task.CompletedTask;
    }
}
