using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls.Charts;

/// <summary>
/// A chart of the marks in it: LineMark, AreaMark, BarMark, PointMark and RuleMark. They need a @using Watchious.Controls.Charts.
/// </summary>
/// <remarks>
/// <code>
/// &lt;Chart Description="Heart rate, from 96 to 171"&gt;
///     &lt;LineMark Items="samples" X="s => s.Time" Y="s => s.BeatsPerMinute" Stroke="Colors.Red" /&gt;
/// &lt;/Chart&gt;
/// </code>
/// It is as wide as there is room and 100 high, or as its WidthRequest and HeightRequest say. The marks share both axes. An axis is one of
/// numbers, of dates and times (DateTime, DateTimeOffset or DateOnly), of times of the day (TimeOnly), of durations (TimeSpan), or of
/// categories (a string or an enum), in the order in which the items have them. The chart needs a Description for VoiceOver and TalkBack.
/// </remarks>
public class Chart : View
{
    private readonly List<ChartMark> _marks = [];
    private ChartPlot? _plot;
    private int _next;

    /// <summary>The marks, the first one behind the others.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>Where the X axis begins, instead of at the first value.</summary>
    [Parameter]
    public object? XFrom { get; set; }

    /// <summary>Where the X axis ends, instead of at the last value.</summary>
    [Parameter]
    public object? XThrough { get; set; }

    /// <summary>Where the Y axis begins. Without it that is a round number below the lowest value, or 0 for bars.</summary>
    [Parameter]
    public object? YFrom { get; set; }

    /// <summary>Where the Y axis ends. Without it that is a round number above the highest value.</summary>
    [Parameter]
    public object? YThrough { get; set; }

    /// <summary>How the values along the X axis are written, as in ToString: "HH:mm", "ddd" or "0 km".</summary>
    [Parameter]
    public string? XFormat { get; set; }

    /// <summary>How the values along the Y axis are written, as in ToString: "0 bpm" or "0.0".</summary>
    [Parameter]
    public string? YFormat { get; set; }

    /// <summary>Whether the X axis has its values below the chart.</summary>
    [Parameter]
    public bool ShowsXAxis { get; set; } = true;

    /// <summary>Whether the Y axis has its lines, and its values beside the chart.</summary>
    [Parameter]
    public bool ShowsYAxis { get; set; } = true;

    // Blazor sets the marks' parameters in the order of the page and leaves out marks that didn't change, which keep their place. Only marks
    // that change places by their @key still come in their old order then, and in the new one from the next render on.
    internal void Show(ChartMark mark)
    {
        var index = _marks.IndexOf(mark);
        if (index < 0 || index < _next)
        {
            _marks.Remove(mark);
            index = index < 0 ? _next : _next - 1;
            _marks.Insert(index, mark);
        }

        _next = index + 1;
        _plot?.Refresh();
    }

    internal void Remove(ChartMark mark)
    {
        var index = _marks.IndexOf(mark);
        _marks.RemoveAt(index);
        _next -= index < _next ? 1 : 0;
        _plot?.Refresh();
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        _next = 0;
        builder.OpenComponent<CascadingValue<Chart>>(0);
        builder.AddComponentParameter(1, nameof(CascadingValue<Chart>.Value), this);
        builder.AddComponentParameter(2, nameof(CascadingValue<Chart>.IsFixed), true);
        builder.AddComponentParameter(3, nameof(CascadingValue<Chart>.ChildContent), ChildContent);
        builder.CloseComponent();
        // The axes depend on every mark. Blazor renders this one after the marks above have got their parameters.
        builder.OpenComponent<ChartPlot>(4);
        builder.AddComponentParameter(5, nameof(ChartPlot.ChildContent), (RenderFragment)BuildPlot);
        builder.AddComponentReferenceCapture(6, plot => _plot = (ChartPlot)plot);
        builder.CloseComponent();
    }

    private void BuildPlot(RenderTreeBuilder builder)
    {
        var drawing = ChartDrawing.Of(this, _marks);
        builder.OpenElement(0, nameof(Chart));
        builder.AddAttribute(1, "Marks", drawing.Marks);
        builder.AddAttribute(2, "XLabels", ProtocolValue.UnlessEmpty(drawing.XLabels));
        builder.AddAttribute(3, "YLabels", ProtocolValue.UnlessEmpty(drawing.YLabels));
        AddViewAttributes(builder);
        builder.CloseElement();
    }
}

internal sealed class ChartPlot : ComponentBase
{
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    public void Refresh()
    {
        StateHasChanged();
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.AddContent(0, ChildContent);
    }
}
