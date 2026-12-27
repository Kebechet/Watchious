using System.Text;
using Watchious.Controls.Shapes;

namespace Watchious.Controls.Charts;

// What the hosts draw of a chart. Every place is a part of the chart's own area without the texts beside it: 0 0 is its top left, 1 1 its
// bottom right. Only the watch knows how large that is, and how large the texts are.
//
// Marks: first how far lines and points reach beyond their places, then a line for each mark, its parts split by tabs:
//   area <opacity> <brush> <path>
//   line <brush> <width> <dashes> <path>
//   bars <brush> <radius of the corners> <left top right bottom of each>
//   points <brush> <diameter> <x y of each>
//   note x|y <place> <text>, beside a line across the chart
// XLabels, YLabels: a line for each value, its place, whether there is a line across the chart, and its text, split by tabs.
internal sealed record ChartDrawing(string Marks, string XLabels, string YLabels)
{
    // How much of its part of the axis a bar takes.
    private const double BarWidth = 0.7;

    // The areas behind a line let the page show through.
    private const string AreaOpacity = "0.35";

    // The highest and lowest point of this many parts of a line are all that a watch's screen can show of it.
    private const int MostParts = 200;

    public static ChartDrawing Of(Chart chart, IReadOnlyList<ChartMark> marks)
    {
        var xAxis = new ChartAxis("X", chart.XFormat);
        var yAxis = new ChartAxis("Y", chart.YFormat);
        var xFrom = xAxis.Read(chart.XFrom);
        var xThrough = xAxis.Read(chart.XThrough);
        var yFrom = yAxis.Read(chart.YFrom);
        var yThrough = yAxis.Read(chart.YThrough);
        var layers = marks.Select(mark => mark.Read()).Select(data => new Layer(data, [.. data.Values.Select(value => new Item(
            xAxis.Read(value.X), yAxis.Read(value.Y), xAxis.Read(value.XEnd), yAxis.Read(value.YEnd), value.Fill))])).ToList();

        var bars = layers.Where(layer => layer.Data.Kind == MarkKind.Bar).ToList();
        // As in Swift Charts, bars with a category only as their Y go to the right.
        var areBarsHorizontal = bars.Exists(layer => layer.Items.Exists(item => item.XEnd is not null)) || (yAxis.IsCategory && !xAxis.IsCategory);
        var thickness = BarWidth * SlotOf(bars.SelectMany(layer => layer.Items).Select(item => areBarsHorizontal ? item.Y : item.X), areBarsHorizontal ? yAxis : xAxis);
        var rectangles = Stack(bars, areBarsHorizontal, thickness);
        var slot = thickness / BarWidth / 2;

        var xs = layers.Where(layer => layer.Data.Kind != MarkKind.Bar).SelectMany(layer => layer.Items).SelectMany(item => new[] { item.X, item.XEnd })
            .Concat(rectangles.SelectMany(bar => areBarsHorizontal ? new double?[] { bar.Left, bar.Right } : [bar.Middle - slot, bar.Middle + slot])).ToList();
        var ys = layers.Where(layer => layer.Data.Kind != MarkKind.Bar).SelectMany(layer => layer.Items).SelectMany(item => new[] { item.Y, item.YEnd })
            .Concat(rectangles.SelectMany(bar => areBarsHorizontal ? new double?[] { bar.Middle - slot, bar.Middle + slot } : [bar.Bottom, bar.Top])).ToList();
        xAxis.SetRange(xs.Min(), xs.Max(), xFrom, xThrough, isRound: areBarsHorizontal);
        yAxis.SetRange(ys.Min(), ys.Max(), yFrom, yThrough, isRound: !areBarsHorizontal);

        var area = new Area(xAxis, yAxis);
        var text = new StringBuilder();
        // Of a line half is beyond its place, and of a point too.
        text.Append(Shape.Number(layers.Select(layer => layer.Data.Kind is MarkKind.Line or MarkKind.Rule or MarkKind.Point ? layer.Data.Size / 2 : 0)
            .DefaultIfEmpty().Max()));
        foreach (var layer in layers)
        {
            Append(text, layer, area, [.. rectangles.Where(bar => bar.Layer == layer)]);
        }

        return new ChartDrawing(
            text.ToString(),
            chart.ShowsXAxis ? Write(xAxis, area.X, hasLines: areBarsHorizontal && !xAxis.IsCategory) : "",
            chart.ShowsYAxis ? Write(yAxis, area.Y, hasLines: !yAxis.IsCategory) : "");
    }

    private static void Append(StringBuilder text, Layer layer, Area area, List<Bar> bars)
    {
        var (data, items) = layer;
        var brush = (data.Brush ?? ThemeColors.Primary).ToProtocol();
        switch (data.Kind)
        {
            case MarkKind.Line:
                AppendLine(text, data, brush, PathOf(Split(items).Select(part => Thin(part).ConvertAll(area.PointOf)), data.IsSmooth));
                break;

            case MarkKind.Rule when items[0].Y is not null || items[0].X is not null:
                var isAcross = items[0].Y is not null;
                var place = isAcross ? area.Y(items[0].Y!.Value) : area.X(items[0].X!.Value);
                AppendLine(text, data, brush, PathOf([isAcross ? [new Point(0, place), new Point(1, place)] : [new Point(place, 0), new Point(place, 1)]], isSmooth: false));
                if (!string.IsNullOrEmpty(data.Text))
                {
                    text.Append($"\nnote\t{(isAcross ? 'y' : 'x')}\t{Number(place)}\t{OneLine(data.Text)}");
                }

                break;

            case MarkKind.Area:
                var bottom = area.Y(area.YAxis.Nearest(0));
                var path = PathOfAreas(Split(items).Select(Thin), area, bottom, data.IsSmooth);
                if (path.Length > 0)
                {
                    text.Append($"\narea\t{(data.Brush is null ? AreaOpacity : "1")}\t{brush}\t{path}");
                }

                break;

            case MarkKind.Bar:
                foreach (var group in bars.GroupBy(bar => bar.Fill?.ToProtocol() ?? brush))
                {
                    text.Append($"\nbars\t{group.Key}\t{Size(data.Size)}\t");
                    text.AppendJoin(' ', group.SelectMany(area.EdgesOf).Select(Number));
                }

                break;

            case MarkKind.Point:
                var points = items.Where(item => item.X is not null && item.Y is not null).Select(area.PointOf).ToList();
                if (points.Count > 0)
                {
                    text.Append($"\npoints\t{brush}\t{Size(data.Size)}\t");
                    text.AppendJoin(' ', points.SelectMany(point => new[] { point.X, point.Y }).Select(Number));
                }

                break;
        }
    }

    private static void AppendLine(StringBuilder text, MarkData data, string? brush, string path)
    {
        if (path.Length > 0 && data.Size > 0)
        {
            text.Append($"\nline\t{brush}\t{Size(data.Size)}\t{Shape.DashesToProtocol(data.Dashes)}\t{path}");
        }
    }

    private static string Write(ChartAxis axis, Func<double, double> placeOf, bool hasLines)
    {
        return string.Join('\n', axis.Labels().Select(label => $"{Number(placeOf(label.Value))}\t{(hasLines ? 1 : 0)}\t{OneLine(label.Text)}"));
    }

    // The bars with their ends, and those at the same place on top of each other: up from 0 and down from it.
    private static List<Bar> Stack(List<Layer> layers, bool isHorizontal, double thickness)
    {
        var ends = new Dictionary<(double Place, bool IsNegative), double>();
        var bars = new List<Bar>();
        foreach (var layer in layers)
        {
            foreach (var item in layer.Items)
            {
                var middle = isHorizontal ? item.Y : item.X;
                var value = isHorizontal ? item.X : item.Y;
                var end = isHorizontal ? item.XEnd : item.YEnd;
                if (middle is null || value is null)
                {
                    continue;
                }

                if (end is null)
                {
                    var place = (middle.Value, value < 0);
                    end = value + ends.GetValueOrDefault(place);
                    value = ends.GetValueOrDefault(place);
                    ends[place] = end.Value;
                }

                var low = Math.Min(value.Value, end.Value);
                var high = Math.Max(value.Value, end.Value);
                bars.Add(isHorizontal
                    ? new Bar(layer, middle.Value, low, middle.Value + thickness / 2, high, middle.Value - thickness / 2, item.Fill)
                    : new Bar(layer, middle.Value, middle.Value - thickness / 2, high, middle.Value + thickness / 2, low, item.Fill));
            }
        }

        return bars;
    }

    // How much of the axis there is for each bar: the least distance between two of them.
    private static double SlotOf(IEnumerable<double?> places, ChartAxis axis)
    {
        var sorted = places.OfType<double>().Distinct().Order().ToList();
        return axis.IsCategory || sorted.Count < 2 ? axis.Unit : sorted.Zip(sorted.Skip(1), (first, second) => second - first).Min();
    }

    // The parts of a line between its gaps.
    private static IEnumerable<List<Item>> Split(IEnumerable<Item> items)
    {
        var part = new List<Item>();
        foreach (var item in items)
        {
            if (item.X is not null && item.Y is not null)
            {
                part.Add(item);
            }
            else if (part.Count > 0)
            {
                yield return part;
                part = [];
            }
        }

        if (part.Count > 0)
        {
            yield return part;
        }
    }

    private static List<Item> Thin(List<Item> items)
    {
        if (items.Count <= 2 * MostParts)
        {
            return items;
        }

        var thinned = new List<Item> { items[0] };
        for (var part = 0; part < MostParts; part++)
        {
            var from = part * items.Count / MostParts;
            var count = (part + 1) * items.Count / MostParts - from;
            var values = Enumerable.Range(from, count);
            var lowest = values.MinBy(index => items[index].Y);
            var highest = values.MaxBy(index => items[index].Y);
            thinned.Add(items[Math.Min(lowest, highest)]);
            if (lowest != highest)
            {
                thinned.Add(items[Math.Max(lowest, highest)]);
            }
        }

        thinned.Add(items[^1]);
        return thinned;
    }

    private static string PathOf(IEnumerable<List<Point>> parts, bool isSmooth)
    {
        var path = new StringBuilder();
        foreach (var part in parts)
        {
            path.Append($" M {Number(part[0].X)} {Number(part[0].Y)}");
            AppendWay(path, part, isSmooth);
            if (part.Count == 1)
            {
                // A line without a length is a dot, with its round ends.
                path.Append($" L {Number(part[0].X)} {Number(part[0].Y)}");
            }
        }

        return Finish(path);
    }

    private static string PathOfAreas(IEnumerable<List<Item>> parts, Area area, double bottom, bool isSmooth)
    {
        var path = new StringBuilder();
        foreach (var part in parts)
        {
            var edge = part.ConvertAll(area.PointOf);
            var back = part.ConvertAll(item => new Point(area.X(item.X!.Value), item.YEnd is null ? bottom : area.Y(item.YEnd.Value)));
            back.Reverse();
            path.Append($" M {Number(edge[0].X)} {Number(edge[0].Y)}");
            AppendWay(path, edge, isSmooth);
            path.Append($" L {Number(back[0].X)} {Number(back[0].Y)}");
            AppendWay(path, part.TrueForAll(item => item.YEnd is null) ? [back[0], back[^1]] : back, isSmooth);
            path.Append(" Z");
        }

        return Finish(path);
    }

    // As a PathGeometry whose own size is the whole area, so that the hosts stretch it over theirs.
    private static string Finish(StringBuilder path)
    {
        return path.Length == 0 ? "" : $"path Nonzero 0 0 1 1{path}";
    }

    private static void AppendWay(StringBuilder path, List<Point> points, bool isSmooth)
    {
        var isCurve = isSmooth && points.Count > 2 && IsOneWay(points);
        var slopes = isCurve ? SlopesOf(points) : [];
        for (var index = 1; index < points.Count; index++)
        {
            var from = points[index - 1];
            var to = points[index];
            if (isCurve)
            {
                var third = (to.X - from.X) / 3;
                path.Append($" C {Number(from.X + third)} {Number(from.Y + third * slopes[index - 1])} {Number(to.X - third)} {Number(to.Y - third * slopes[index])}");
                path.Append($" {Number(to.X)} {Number(to.Y)}");
            }
            else
            {
                path.Append($" L {Number(to.X)} {Number(to.Y)}");
            }
        }
    }

    private static bool IsOneWay(List<Point> points)
    {
        var steps = points.Zip(points.Skip(1), (first, second) => Math.Sign(second.X - first.X)).Distinct().ToList();
        return steps.Count == 1 && steps[0] != 0;
    }

    // Of the curve that never goes beyond its points: https://en.wikipedia.org/wiki/Monotone_cubic_interpolation, with the slopes of
    // Steffen's method (https://ui.adsabs.harvard.edu/abs/1990A%26A...239..443S), which needs only the points beside each one.
    private static double[] SlopesOf(List<Point> points)
    {
        var last = points.Count - 1;
        var slopes = new double[points.Count];
        for (var index = 1; index < last; index++)
        {
            var before = points[index].X - points[index - 1].X;
            var after = points[index + 1].X - points[index].X;
            var slopeBefore = (points[index].Y - points[index - 1].Y) / before;
            var slopeAfter = (points[index + 1].Y - points[index].Y) / after;
            var middle = (slopeBefore * after + slopeAfter * before) / (before + after);
            var least = Math.Min(Math.Min(Math.Abs(slopeBefore), Math.Abs(slopeAfter)), Math.Abs(middle) / 2);
            slopes[index] = (Math.Sign(slopeBefore) + Math.Sign(slopeAfter)) * least;
        }

        slopes[0] = EndSlope(points[0], points[1], slopes[1]);
        slopes[last] = EndSlope(points[last], points[last - 1], slopes[last - 1]);
        return slopes;
    }

    private static double EndSlope(Point end, Point next, double nextSlope)
    {
        var slope = (next.Y - end.Y) / (next.X - end.X);
        var free = (3 * slope - nextSlope) / 2;
        return free * slope <= 0 ? 0 : Math.Abs(free) > 3 * Math.Abs(slope) ? 3 * slope : free;
    }

    // To a ten-thousandth of the chart, which no screen shows.
    private static string Number(double value)
    {
        return Shape.Rounded(Math.Clamp(value, -1000, 1000), digits: 4);
    }

    private static string Size(double value)
    {
        return Shape.Number(Math.Max(value, 0));
    }

    private static string OneLine(string text)
    {
        return text.ReplaceLineEndings(" ").Replace('\t', ' ');
    }

    private sealed record Layer(MarkData Data, List<Item> Items);

    private sealed record Item(double? X, double? Y, double? XEnd, double? YEnd, Brush? Fill);

    private sealed record Bar(Layer Layer, double Middle, double Left, double Top, double Right, double Bottom, Brush? Fill);

    private sealed record Area(ChartAxis XAxis, ChartAxis YAxis)
    {
        public double X(double value) => XAxis.Place(value);

        // The first of the categories is at the top, as one reads them, the lowest number at the bottom.
        public double Y(double value) => YAxis.IsCategory ? YAxis.Place(value) : 1 - YAxis.Place(value);

        public Point PointOf(Item item) => new(X(item.X!.Value), Y(item.Y!.Value));

        public double[] EdgesOf(Bar bar)
        {
            var (first, second) = (Y(bar.Top), Y(bar.Bottom));
            return [X(bar.Left), Math.Min(first, second), X(bar.Right), Math.Max(first, second)];
        }
    }
}
