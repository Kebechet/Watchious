using Microsoft.AspNetCore.Components;

namespace Watchious.Controls.Shapes;

/// <summary>Any form, written as in an SVG file.</summary>
/// <remarks>
/// <code>
/// &lt;Path Data="M 12,2 L 22,22 L 12,17 L 2,22 Z" Fill="Colors.White" Aspect="Stretch.Uniform" WidthRequest="40" HeightRequest="40" /&gt;
/// </code>
/// </remarks>
public sealed class Path : Shape
{
    private string? _parsedData;
    private string _geometry = "";

    /// <summary>
    /// The path in SVG's language, which is also MAUI's: M, L, H, V, C, S, Q, T, A and Z, in small letters relative to the last point.
    /// After F1 at its start, the parts that go around in the same direction are filled as one.
    /// </summary>
    /// <exception cref="FormatException">It can't be read. The message says where.</exception>
    [Parameter, EditorRequired]
    public string Data { get; set; } = "";

    /// <summary>How the path gets into the control's size.</summary>
    [Parameter]
    public Stretch Aspect { get; set; }

    private protected override Stretch Stretch => Aspect;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Data == _parsedData)
        {
            return;
        }

        _geometry = PathMarkup.Parse(Data).ToProtocol();
        _parsedData = Data;
    }

    private protected override string ToGeometry()
    {
        return _geometry;
    }
}
