using System.Globalization;
using Microsoft.AspNetCore.Components;
using Watchious.Essentials;

namespace Watchious.Controls.Maps;

/// <summary>MAUI's Polyline: a line on the Map that it is in, such as the way of a walk.</summary>
public sealed class Polyline : NativePart
{
    /// <summary>The positions that it connects. With fewer than two there is no line.</summary>
    [Parameter, EditorRequired]
    public IEnumerable<Location> Geopath { get; set; } = [];

    /// <summary>The color of the line. Null for the blue of the watch's own maps.</summary>
    [Parameter]
    public Color? StrokeColor { get; set; }

    /// <summary>How thick it is.</summary>
    [Parameter]
    public double StrokeWidth { get; set; } = 4;

    /// <inheritdoc />
    protected override string PartName => nameof(Polyline);

    /// <inheritdoc />
    protected override void AddNativeAttributes(NativeViewAttributes attributes)
    {
        ArgumentNullException.ThrowIfNull(attributes);
        attributes.Add(nameof(StrokeColor), StrokeColor);
        attributes.Add(nameof(StrokeWidth), StrokeWidth);
        foreach (var (index, piece) in MapText.PiecesOf(Geopath).Index())
        {
            attributes.Add(string.Create(CultureInfo.InvariantCulture, $"Path{index}"), piece);
        }
    }
}
