using System.Globalization;

namespace Watchious.Controls.Charts;

// One of a chart's two axes: turns the page's values into numbers (seconds for times) and finds the ones to write beside the chart.
internal sealed class ChartAxis
{
    private const double Minute = 60;
    private const double Hour = 60 * Minute;
    private const double Day = 24 * Hour;

    // How many parts the lines or values divide an axis into at most. A watch has no room for more.
    private const int Parts = 4;

    private static readonly double[] _timeSteps =
        [1, 5, 10, 15, 30, Minute, 2 * Minute, 5 * Minute, 10 * Minute, 15 * Minute, 30 * Minute, Hour, 2 * Hour, 3 * Hour, 6 * Hour, 12 * Hour, Day];

    private readonly string _name;
    private readonly string? _format;
    private readonly List<string> _categories = [];
    private AxisKind? _kind;
    private double? _step;

    public ChartAxis(string name, string? format)
    {
        _name = name;
        _format = format;
    }

    public bool IsCategory => _kind is AxisKind.Category;

    // How far apart two values are at least, where there is only one: a bar needs a width.
    public double Unit => _kind switch
    {
        AxisKind.Date => Day,
        AxisKind.Time or AxisKind.TimeOfDay or AxisKind.Duration => Minute,
        _ => 1,
    };

    public double From { get; private set; }

    public double Through { get; private set; } = 1;

    // Null for a value that isn't there, or that isn't a number. A category is at the middle of its part.
    public double? Read(object? value)
    {
        if (value is null)
        {
            return null;
        }

        var kind = KindOf(value);
        if (_kind is null)
        {
            _kind = kind;
        }
        else if (_kind != kind && !(IsDay(_kind.Value) && IsDay(kind)))
        {
            throw new InvalidOperationException(
                $"The {_name} of a chart's marks has values of different kinds: {value} is of the type {value.GetType()}, others are {Describe(_kind.Value)}.");
        }
        else if (kind == AxisKind.Time)
        {
            _kind = kind;
        }

        var number = kind switch
        {
            AxisKind.Date => SecondsOf(((DateOnly)value).ToDateTime(TimeOnly.MinValue)),
            AxisKind.Time => value is DateTimeOffset offset ? SecondsOf(offset.UtcDateTime) : SecondsOf((DateTime)value),
            AxisKind.TimeOfDay => ((TimeOnly)value).ToTimeSpan().TotalSeconds,
            AxisKind.Duration => ((TimeSpan)value).TotalSeconds,
            AxisKind.Number => Convert.ToDouble(value, CultureInfo.InvariantCulture),
            _ => PlaceOf(value.ToString() ?? ""),
        };
        return double.IsFinite(number) ? number : null;
    }

    // lowest and highest are of what the marks show, from and through what the page asks for.
    public void SetRange(double? lowest, double? highest, double? from, double? through, bool isRound)
    {
        if (IsCategory)
        {
            Through = Math.Max(_categories.Count, 1);
            return;
        }

        From = from ?? lowest ?? through - 1 ?? 0;
        Through = through ?? highest ?? From + 1;
        if (Through <= From)
        {
            // One value, or none: it is in the middle.
            From -= from is null ? Unit : 0;
            Through = (from is null ? From + Unit : From) + Unit;
        }

        if (isRound && _kind is AxisKind.Number or AxisKind.Duration)
        {
            var step = Step();
            _step = step;
            From = from ?? Math.Floor(From / step + 1e-9) * step;
            Through = through ?? Math.Ceiling(Through / step - 1e-9) * step;
        }
    }

    public double Place(double value)
    {
        return (value - From) / (Through - From);
    }

    public double Nearest(double value)
    {
        return Math.Clamp(value, From, Through);
    }

    // The values to write, each with its text.
    public IEnumerable<(double Value, string Text)> Labels()
    {
        return _kind switch
        {
            null => [],
            AxisKind.Category => _categories.Select((category, index) => (index + 0.5, category)),
            AxisKind.Date or AxisKind.Time => Dates(),
            _ => Steps(_step ?? Step()),
        };
    }

    private IEnumerable<(double Value, string Text)> Steps(double step)
    {
        for (var index = Math.Ceiling(From / step - 1e-9); index * step <= Through + step * 1e-9; index++)
        {
            var value = index * step;
            yield return (value, _kind switch
            {
                AxisKind.TimeOfDay => new TimeOnly((long)Math.Round(value % Day * TimeSpan.TicksPerSecond)).ToString(
                    _format ?? (step < Minute ? "T" : "t"), CultureInfo.CurrentCulture),
                AxisKind.Duration => WriteDuration(TimeSpan.FromSeconds(value)),
                _ => (value + 0.0).ToString(_format ?? $"N{Math.Max(0, (int)Math.Ceiling(-Math.Log10(step) - 1e-9))}", CultureInfo.CurrentCulture),
            });
        }
    }

    private string WriteDuration(TimeSpan value)
    {
        return value.ToString(_format ?? (Through >= Hour ? @"h\:mm" : @"m\:ss"), CultureInfo.CurrentCulture);
    }

    // Round ones on the clock and the calendar of the watch, so also when it changes to or from summer time.
    private IEnumerable<(double Value, string Text)> Dates()
    {
        var first = LocalOf(From);
        var last = LocalOf(Through);
        var length = Through - From;
        var step = _timeSteps.FirstOrDefault(step => length / step <= Parts);
        // Each day of a week has its name.
        var days = length <= 7 * Day + Hour ? 1 : length <= 7 * Day * Parts + Hour ? 7 : 0;
        if (_kind is AxisKind.Date || step is 0 or Day)
        {
            if (days == 0)
            {
                var months = new[] { 1, 2, 3, 6, 12, 24, 60, 120 }.FirstOrDefault(months => length / (30 * Day * months) <= Parts, 1200);
                return Every(new DateTime(first.Year, 1, 1), date => date.AddMonths(months), months >= 12 ? "yyyy" : "MMM");
            }

            return Every(first.Date < first ? first.Date.AddDays(1) : first.Date, date => date.AddDays(days), days == 1 ? "ddd" : ShortDate());
        }

        return Every(first.Date, date => date.AddSeconds(step), step < Minute ? "T" : "t");

        IEnumerable<(double Value, string Text)> Every(DateTime start, Func<DateTime, DateTime> next, string format)
        {
            for (var date = start; date <= last; date = next(date))
            {
                if (date >= first)
                {
                    yield return (SecondsOf(DateTime.SpecifyKind(date, DateTimeKind.Local)), date.ToString(_format ?? format, CultureInfo.CurrentCulture));
                }
            }
        }
    }

    // The culture's order and signs without the year: "M/d", "d. M." or "dd.MM.".
    private static string ShortDate()
    {
        var pattern = CultureInfo.CurrentCulture.DateTimeFormat.ShortDatePattern;
        var start = pattern.IndexOf('y');
        if (start < 0)
        {
            return pattern;
        }

        var end = pattern.LastIndexOf('y') + 1;
        return start == 0 ? pattern[end..].TrimStart('-', '/', '.', ' ') : pattern[..start].TrimEnd('-', '/', ' ') + pattern[end..].TrimStart();
    }

    // The smallest round step that divides the axis into no more parts than there is room for.
    private double Step()
    {
        var least = (Through - From) / Parts;
        if (_kind is AxisKind.TimeOfDay or AxisKind.Duration && least <= Day)
        {
            return _timeSteps.First(step => step >= least - 1e-9);
        }

        var power = Math.Pow(10, Math.Floor(Math.Log10(least)));
        return new[] { 1, 2, 5, 10 }.First(factor => factor * power >= least * (1 - 1e-9)) * power;
    }

    private double PlaceOf(string category)
    {
        var index = _categories.IndexOf(category);
        if (index < 0)
        {
            index = _categories.Count;
            _categories.Add(category);
        }

        return index + 0.5;
    }

    private static double SecondsOf(DateTime value)
    {
        return (double)value.ToUniversalTime().Ticks / TimeSpan.TicksPerSecond;
    }

    private static DateTime LocalOf(double seconds)
    {
        return new DateTime((long)Math.Round(seconds * TimeSpan.TicksPerSecond), DateTimeKind.Utc).ToLocalTime();
    }

    private static bool IsDay(AxisKind kind)
    {
        return kind is AxisKind.Date or AxisKind.Time;
    }

    private static AxisKind KindOf(object value)
    {
        return value switch
        {
            DateOnly => AxisKind.Date,
            DateTime or DateTimeOffset => AxisKind.Time,
            TimeOnly => AxisKind.TimeOfDay,
            TimeSpan => AxisKind.Duration,
            Enum or bool or char or string => AxisKind.Category,
            IConvertible => AxisKind.Number,
            _ => AxisKind.Category,
        };
    }

    private static string Describe(AxisKind kind)
    {
        return kind switch
        {
            AxisKind.Number => "numbers",
            AxisKind.Date or AxisKind.Time => "dates",
            AxisKind.TimeOfDay => "times of the day",
            AxisKind.Duration => "durations",
            _ => "categories",
        };
    }

    private enum AxisKind
    {
        Number,
        Date,
        Time,
        TimeOfDay,
        Duration,
        Category,
    }
}
