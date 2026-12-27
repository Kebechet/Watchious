using System.Globalization;

namespace Watchious.Controls.Shapes;

// Reads a Path's Data: SVG's path language (https://www.w3.org/TR/SVG2/paths.html#PathData), after MAUI's F0 or F1 for how it is filled.
internal sealed class PathMarkup
{
    private const string Commands = "MLHVCSQTAZ";

    private readonly string _data;
    private readonly PathGeometry _path = new();
    private int _position;

    // The second control point of the last curve, which S and T go on from.
    private Point? _lastCubic;
    private Point? _lastQuad;

    private PathMarkup(string data)
    {
        _data = data;
    }

    public static PathGeometry Parse(string data)
    {
        return new PathMarkup(data ?? "").Read();
    }

    private PathGeometry Read()
    {
        SkipSeparators();
        if (_position < _data.Length && _data[_position] is 'F' or 'f')
        {
            _position++;
            _path.IsNonzero = ReadFlag();
        }

        var command = '\0';
        for (SkipSeparators(); _position < _data.Length; SkipSeparators())
        {
            var next = _data[_position];
            if (char.IsAsciiLetter(next))
            {
                if (!Commands.Contains(char.ToUpperInvariant(next)))
                {
                    throw Error($"'{next}' isn't a command");
                }

                if (command == '\0' && next is not 'M' and not 'm')
                {
                    throw Error("a path starts with M");
                }

                command = next;
                _position++;
            }
            else if (command is '\0' or 'Z' or 'z')
            {
                throw Error(command == '\0' ? "a path starts with M" : "a command is missing after Z");
            }

            Run(char.ToUpperInvariant(command), char.IsAsciiLetterLower(command));

            // More points after M are lines.
            command = command switch
            {
                'M' => 'L',
                'm' => 'l',
                _ => command,
            };
        }

        return _path;
    }

    private void Run(char command, bool isRelative)
    {
        var from = isRelative ? _path.Current : default;
        var (lastCubic, lastQuad) = (_lastCubic, _lastQuad);
        _lastCubic = null;
        _lastQuad = null;
        switch (command)
        {
            case 'M':
                _path.MoveTo(ReadPoint(from));
                break;
            case 'L':
                _path.LineTo(ReadPoint(from));
                break;
            case 'H':
                _path.LineTo(new Point(from.X + ReadNumber(), _path.Current.Y));
                break;
            case 'V':
                _path.LineTo(new Point(_path.Current.X, from.Y + ReadNumber()));
                break;
            case 'C':
                AddCubic(ReadPoint(from), from);
                break;
            case 'S':
                AddCubic(Mirrored(lastCubic), from);
                break;
            case 'Q':
                AddQuad(ReadPoint(from), from);
                break;
            case 'T':
                AddQuad(Mirrored(lastQuad), from);
                break;
            case 'A':
                _path.ArcTo(ReadNumber(), ReadNumber(), ReadNumber(), ReadFlag(), ReadFlag(), ReadPoint(from));
                break;
            default:
                _path.Close();
                break;
        }
    }

    private void AddCubic(Point control1, Point from)
    {
        var control2 = ReadPoint(from);
        _path.CurveTo(control1, control2, ReadPoint(from));
        _lastCubic = control2;
    }

    private void AddQuad(Point control, Point from)
    {
        _path.QuadTo(control, ReadPoint(from));
        _lastQuad = control;
    }

    // On the other side of the current point, so that the curve goes on without a corner.
    private Point Mirrored(Point? control)
    {
        var current = _path.Current;
        return control is null ? current : new Point(2 * current.X - control.Value.X, 2 * current.Y - control.Value.Y);
    }

    private Point ReadPoint(Point from)
    {
        var x = ReadNumber();
        return new Point(from.X + x, from.Y + ReadNumber());
    }

    // A single digit, which may stand right before the next number: "a1 1 0 01 5 5".
    private bool ReadFlag()
    {
        SkipSeparators();
        if (_position == _data.Length || _data[_position] is not ('0' or '1'))
        {
            throw Error("0 or 1 is missing");
        }

        return _data[_position++] == '1';
    }

    private double ReadNumber()
    {
        SkipSeparators();
        var start = _position;
        SkipSign();
        var digits = SkipDigits();
        if (_position < _data.Length && _data[_position] == '.')
        {
            _position++;
            digits += SkipDigits();
        }

        if (digits == 0)
        {
            _position = start;
            throw Error("a number is missing");
        }

        var end = _position;
        if (_position < _data.Length && _data[_position] is 'e' or 'E')
        {
            _position++;
            SkipSign();
            _position = SkipDigits() == 0 ? end : _position;
        }

        return double.Parse(_data.AsSpan(start.._position), NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    private void SkipSign()
    {
        if (_position < _data.Length && _data[_position] is '+' or '-')
        {
            _position++;
        }
    }

    private int SkipDigits()
    {
        var start = _position;
        while (_position < _data.Length && char.IsAsciiDigit(_data[_position]))
        {
            _position++;
        }

        return _position - start;
    }

    private void SkipSeparators()
    {
        while (_position < _data.Length && (char.IsWhiteSpace(_data[_position]) || _data[_position] == ','))
        {
            _position++;
        }
    }

    private FormatException Error(string problem)
    {
        return new FormatException($"The Data of a Path can't be read: {problem} at position {_position} of \"{_data}\".");
    }
}
