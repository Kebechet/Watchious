using System.Numerics;
using System.Text;
using Watchious.Controls.Shapes;

namespace Watchious.Controls.Graphics;

// Writes down what an IDrawable draws, for the hosts to draw it again. The first line has the picture's width and height, and each other one
// a step, whose parts have a tab between them:
//   fill       how solid it is, the brush, what the brush is relative to ("x y width height"), the form (a PathGeometry)
//   line       how solid it is, the color, "width cap join miterLimit dashOffset" and the dashes, the form
//   text       how solid it is, the color, "size weight", the font's name, "x y Left" or "x y width height Left Top", the text
//   clip       the form
//   transform  "m11 m12 m21 m22 m31 m32"
//   save and restore
// What isn't set is empty.
internal sealed class RecordingCanvas : ICanvas
{
    // A line break in a text, as a line of its own is the next step. Hosts make it one again.
    private const char LineSeparator = '\u2028';

    private readonly StringBuilder _steps = new();
    private readonly Stack<State> _saved = new();
    private State _state = new();

    public Color StrokeColor
    {
        set => _state = _state with { StrokeColor = value };
    }

    public float StrokeSize
    {
        set => _state = _state with { StrokeSize = value };
    }

    public float[]? StrokeDashPattern
    {
        set => _state = _state with { StrokeDashPattern = value };
    }

    public float StrokeDashOffset
    {
        set => _state = _state with { StrokeDashOffset = value };
    }

    public LineCap StrokeLineCap
    {
        set => _state = _state with { StrokeLineCap = value };
    }

    public LineJoin StrokeLineJoin
    {
        set => _state = _state with { StrokeLineJoin = value };
    }

    public float MiterLimit
    {
        set => _state = _state with { MiterLimit = value };
    }

    public Color FillColor
    {
        set => _state = _state with { Fill = value, FillArea = null };
    }

    public Color FontColor
    {
        set => _state = _state with { FontColor = value };
    }

    public float FontSize
    {
        set => _state = _state with { FontSize = value };
    }

    public Font Font
    {
        set => _state = _state with { Font = value };
    }

    public float Alpha
    {
        set => _state = _state with { Alpha = value };
    }

    public static string Record(IDrawable? drawable, double width, double height)
    {
        var canvas = new RecordingCanvas();
        drawable?.Draw(canvas, new RectF(0, 0, (float)width, (float)height));
        while (canvas.RestoreState())
        {
        }

        return $"{Shape.Number(width)} {Shape.Number(height)}{canvas._steps}";
    }

    public void SetFillPaint(Brush paint, RectF rectangle)
    {
        _state = _state with { Fill = paint, FillArea = rectangle };
    }

    public void DrawLine(float x1, float y1, float x2, float y2)
    {
        DrawPath(new PathF().MoveTo(x1, y1).LineTo(x2, y2));
    }

    public void DrawRectangle(float x, float y, float width, float height)
    {
        DrawRoundedRectangle(x, y, width, height, 0);
    }

    public void FillRectangle(float x, float y, float width, float height)
    {
        FillRoundedRectangle(x, y, width, height, 0);
    }

    public void DrawRoundedRectangle(float x, float y, float width, float height, float cornerRadius)
    {
        DrawPath(RoundedRectangle(x, y, width, height, cornerRadius));
    }

    public void FillRoundedRectangle(float x, float y, float width, float height, float cornerRadius)
    {
        FillPath(RoundedRectangle(x, y, width, height, cornerRadius));
    }

    public void DrawEllipse(float x, float y, float width, float height)
    {
        DrawPath(Ellipse(x, y, width, height));
    }

    public void FillEllipse(float x, float y, float width, float height)
    {
        FillPath(Ellipse(x, y, width, height));
    }

    public void DrawArc(float x, float y, float width, float height, float startAngle, float endAngle, bool clockwise, bool closed)
    {
        DrawPath(ArcOf(x, y, width, height, startAngle, endAngle, clockwise, closed));
    }

    public void FillArc(float x, float y, float width, float height, float startAngle, float endAngle, bool clockwise)
    {
        FillPath(ArcOf(x, y, width, height, startAngle, endAngle, clockwise, closed: true));
    }

    public void DrawPath(PathF path)
    {
        var color = _state.StrokeColor.ToProtocol();
        if (_state.StrokeSize > 0)
        {
            Add("line", Opacity, color, Pen(), path.Geometry.ToProtocol(isNonzero: false));
        }
    }

    public void FillPath(PathF path, WindingMode windingMode = WindingMode.NonZero)
    {
        var brush = _state.Fill?.ToProtocol();
        if (brush is not null)
        {
            var area = _state.FillArea is null ? "" : Numbers(_state.FillArea.Value.X, _state.FillArea.Value.Y, _state.FillArea.Value.Width, _state.FillArea.Value.Height);
            Add("fill", Opacity, brush, area, path.Geometry.ToProtocol(windingMode == WindingMode.NonZero));
        }
    }

    public void DrawString(string value, float x, float y, HorizontalAlignment horizontalAlignment)
    {
        AddText(value.ReplaceLineEndings(" "), $"{Numbers(x, y)} {horizontalAlignment}");
    }

    public void DrawString(
        string value,
        float x,
        float y,
        float width,
        float height,
        HorizontalAlignment horizontalAlignment,
        VerticalAlignment verticalAlignment)
    {
        if (width > 0 && height > 0)
        {
            AddText(value, $"{Numbers(x, y, width, height)} {horizontalAlignment} {verticalAlignment}");
        }
    }

    public void ClipRectangle(float x, float y, float width, float height)
    {
        ClipPath(RoundedRectangle(x, y, width, height, 0));
    }

    public void ClipPath(PathF path, WindingMode windingMode = WindingMode.NonZero)
    {
        Add("clip", path.Geometry.ToProtocol(windingMode == WindingMode.NonZero));
    }

    public void Rotate(float degrees)
    {
        ConcatenateTransform(Matrix3x2.CreateRotation(degrees * MathF.PI / 180));
    }

    public void Rotate(float degrees, float x, float y)
    {
        ConcatenateTransform(Matrix3x2.CreateRotation(degrees * MathF.PI / 180, new Vector2(x, y)));
    }

    public void Scale(float sx, float sy)
    {
        ConcatenateTransform(Matrix3x2.CreateScale(sx, sy));
    }

    public void Translate(float tx, float ty)
    {
        ConcatenateTransform(Matrix3x2.CreateTranslation(tx, ty));
    }

    public void ConcatenateTransform(Matrix3x2 transform)
    {
        // Six digits, as a thousandth of a turn or of a size is seen at the other end of a long line.
        double[] numbers = [transform.M11, transform.M12, transform.M21, transform.M22, transform.M31, transform.M32];
        Add("transform", string.Join(' ', numbers.Select(number => Shape.Rounded(number, digits: 6))));
    }

    public void SaveState()
    {
        _saved.Push(_state);
        Add("save");
    }

    public bool RestoreState()
    {
        if (!_saved.TryPop(out var state))
        {
            return false;
        }

        _state = state;
        Add("restore");
        return true;
    }

    private string Opacity => _state.Alpha < 1 ? Shape.Number(Math.Max(_state.Alpha, 0)) : "";

    private string Pen()
    {
        double[] dashes = _state.StrokeDashPattern is null ? [] : [.. _state.StrokeDashPattern.Select(length => (double)length)];
        // Android takes only pairs of a dash and a gap, and no pattern without a length.
        var isDashed = dashes.All(length => length >= 0) && dashes.Sum() > 0;
        double[] pairs = !isDashed ? [] : dashes.Length % 2 == 0 ? dashes : [.. dashes, .. dashes];
        var pen = $"{Numbers(_state.StrokeSize)} {_state.StrokeLineCap} {_state.StrokeLineJoin} {Numbers(_state.MiterLimit, _state.StrokeDashOffset * _state.StrokeSize)}";
        return string.Join(' ', pairs.Select(length => Shape.Number(length * _state.StrokeSize)).Prepend(pen));
    }

    private void AddText(string value, string place)
    {
        var text = value.ReplaceLineEndings("\n").Replace('\n', LineSeparator).Replace('\t', ' ');
        if (text.Length > 0 && _state.FontSize > 0)
        {
            var weight = _state.Font.Weight == 0 ? 400 : _state.Font.Weight;
            Add("text", Opacity, _state.FontColor.ToProtocol(), $"{Numbers(_state.FontSize)} {weight}", _state.Font.Name, place, text);
        }
    }

    private void Add(string step, params ReadOnlySpan<string?> parts)
    {
        _steps.Append('\n').Append(step);
        foreach (var part in parts)
        {
            _steps.Append('\t').Append(part);
        }
    }

    private static PathF RoundedRectangle(float x, float y, float width, float height, float cornerRadius)
    {
        var path = new PathF();
        path.AppendRoundedRectangle(x, y, width, height, cornerRadius);
        return path;
    }

    private static PathF Ellipse(float x, float y, float width, float height)
    {
        var path = new PathF();
        path.AppendEllipse(x, y, width, height);
        return path;
    }

    private static PathF ArcOf(float x, float y, float width, float height, float startAngle, float endAngle, bool clockwise, bool closed)
    {
        var path = new PathF().AddArc(x, y, x + width, y + height, startAngle, endAngle, clockwise);
        if (closed)
        {
            path.Close();
        }

        return path;
    }

    private static string Numbers(params ReadOnlySpan<double> numbers)
    {
        var text = new StringBuilder();
        foreach (var number in numbers)
        {
            text.Append(text.Length == 0 ? "" : " ").Append(Shape.Number(number));
        }

        return text.ToString();
    }

    private sealed record State
    {
        public Color StrokeColor { get; init; } = Colors.White;

        public float StrokeSize { get; init; } = 1;

        public float[]? StrokeDashPattern { get; init; }

        public float StrokeDashOffset { get; init; }

        public LineCap StrokeLineCap { get; init; }

        public LineJoin StrokeLineJoin { get; init; }

        public float MiterLimit { get; init; } = 10;

        public Brush? Fill { get; init; } = new SolidColorBrush(Colors.White);

        public RectF? FillArea { get; init; }

        public Color FontColor { get; init; } = Colors.White;

        public float FontSize { get; init; } = 12;

        public Font Font { get; init; } = Font.Default;

        public float Alpha { get; init; } = 1;
    }
}
