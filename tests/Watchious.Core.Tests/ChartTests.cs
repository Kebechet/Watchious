using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Controls.Charts;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

// What a chart sends: where everything is, as parts of its area (ChartDrawing.cs). The golden file "charts" has all of it.
public class ChartTests
{
    private static readonly DateTime _noon = new(2026, 12, 27, 12, 0, 0);

    [Fact]
    public async Task LineMark_IsAWayThroughItsItems()
    {
        // Act
        var chart = await RenderAsync(Mark<LineMark<Item>>([new(0, 10), new(5, 20), new(10, 15)], ("StrokeThickness", 3.0), ("Stroke", (Brush)Colors.Red)));

        // Assert: from the lowest value, 10, to the highest, 20.
        chart.Attribute("Marks").ShouldBe("1.5\nline\t#FF0000FF\t3\t\tpath Nonzero 0 0 1 1 M 0 1 L 0.5 0 L 1 0.5");
        chart.Attribute("XLabels").ShouldBe("0\t0\t0\n0.5\t0\t5\n1\t0\t10");
        chart.Attribute("YLabels").ShouldBe("1\t1\t10\n0.5\t1\t15\n0\t1\t20");
    }

    [Fact]
    public async Task LineMark_WithAMissingValue_HasAGap()
    {
        // Act
        var chart = await RenderAsync(Mark<LineMark<Item>>([new(0, 0), new(1, 1), new(2, null), new(3, double.NaN), new(4, 1)]));

        // Assert: what is alone is a dot.
        chart.Attribute("Marks").ShouldEndWith("path Nonzero 0 0 1 1 M 0 1 L 0.25 0 M 1 0 L 1 0");
    }

    [Fact]
    public async Task LineMark_WithThousandsOfItems_SendsOnlyItsHighestAndLowestOnes()
    {
        // Arrange
        var items = Enumerable.Range(0, 20_000).Select(index => new Item(index, index % 100 == 50 ? 200 : index % 2)).ToList();

        // Act
        var chart = await RenderAsync(Mark<LineMark<Item>>(items));

        // Assert
        var path = chart.Attribute("Marks")!.Split('\t')[^1];
        path.Count(letter => letter == 'L').ShouldBeInRange(200, 402);
        path.ShouldStartWith("path Nonzero 0 0 1 1 M 0 1 ");
        path.Split(' ').Count(number => number == "0").ShouldBeGreaterThan(190);
        path.ShouldEndWith("L 1 0.995");
    }

    [Fact]
    public async Task LineMark_ThatIsSmooth_NeverGoesBeyondItsItems()
    {
        // Act
        var chart = await RenderAsync(Mark<LineMark<Item>>([new(0, 0), new(1, 0), new(2, 10), new(3, 10), new(4, 2)], ("IsSmooth", true)));

        // Assert: level between equal values, and the heights of the points that make the curve are those of the items or between them.
        var numbers = chart.Attribute("Marks")!.Split('\t')[^1].Split(' ')[6..].Where(part => part is not ("M" or "C")).Select(Parse).ToList();
        numbers.Count.ShouldBe(2 + 4 * 6);
        var heights = numbers.Where((_, index) => index % 2 == 1).ToList();
        heights[..4].ShouldBe([1, 1, 1, 1]);
        heights.ShouldAllBe(height => height >= 0 && height <= 1);
        heights[7..10].ShouldBe([0, 0, 0]);
    }

    [Fact]
    public async Task LineMark_ThatGoesBack_IsNoCurve()
    {
        // Act
        var chart = await RenderAsync(Mark<LineMark<Item>>([new(0, 0), new(2, 1), new(1, 2)], ("IsSmooth", true)));

        // Assert
        chart.Attribute("Marks").ShouldEndWith("M 0 1 L 1 0.5 L 0.5 0");
    }

    [Fact]
    public async Task AreaMark_EndsAtZeroOrAtItsYEnd()
    {
        // Act
        var up = await RenderAsync(Mark<AreaMark<Item>>([new(0, 5), new(1, 10)]), ("YFrom", 0));
        var negative = await RenderAsync(Mark<AreaMark<Item>>([new(0, -5), new(1, 5)]));
        var between = await RenderAsync(Mark<AreaMark<Item>>(
            [new(0, 5, 0), new(1, 10, 5)], ("Fill", (Brush)Colors.Red), ("YEnd", (Func<Item, object?>)(item => item.End))));

        // Assert
        up.Attribute("Marks").ShouldBe("0\narea\t0.35\tPrimary\tpath Nonzero 0 0 1 1 M 0 0.5 L 1 0 L 1 1 L 0 1 Z");
        negative.Attribute("Marks").ShouldEndWith("M 0 1 L 1 0 L 1 0.5 L 0 0.5 Z");
        between.Attribute("Marks").ShouldBe("0\narea\t1\t#FF0000FF\tpath Nonzero 0 0 1 1 M 0 0.5 L 1 0 L 1 0.5 L 0 1 Z");
    }

    [Fact]
    public async Task BarMark_GoesUpFromZero()
    {
        // Act
        var chart = await RenderAsync(Mark<BarMark<Item>>([new("Mon", 50), new("Tue", 100)]));

        // Assert: each has a half of the width, and takes 70 % of it.
        chart.Attribute("Marks").ShouldBe("0\nbars\tPrimary\t2\t0.075 0.5 0.425 1 0.575 0 0.925 1");
        chart.Attribute("XLabels").ShouldBe("0.25\t0\tMon\n0.75\t0\tTue");
        chart.Attribute("YLabels").ShouldBe("1\t1\t0\n0.5\t1\t50\n0\t1\t100");
    }

    [Fact]
    public async Task BarMark_WithAFillOfAnItem_IsDrawnInIt()
    {
        // Act
        var chart = await RenderAsync(Mark<BarMark<Item>>(
            [new("Mon", 50), new("Tue", 100)], ("CornerRadius", 0.0), ("ItemFill", (Func<Item, Brush?>)(item => item.X is "Tue" ? Colors.Lime : null))));

        // Assert
        chart.Attribute("Marks").ShouldBe("0\nbars\tPrimary\t0\t0.075 0.5 0.425 1\nbars\t#00FF00FF\t0\t0.575 0 0.925 1");
    }

    [Fact]
    public async Task BarMark_AtThePlaceOfAnother_IsOnTopOfIt()
    {
        // Act
        var chart = await RenderAsync(builder =>
        {
            Mark<BarMark<Item>>([new("Mon", 20), new("Tue", -20)])(builder);
            Mark<BarMark<Item>>([new("Mon", 20), new("Tue", -20)], ("Fill", (Brush)Colors.Red))(builder);
        });

        // Assert: up from 0, which is in the middle, and down from it.
        chart.Attribute("Marks").ShouldBe(
            "0\nbars\tPrimary\t2\t0.075 0.25 0.425 0.5 0.575 0.5 0.925 0.75\nbars\t#FF0000FF\t2\t0.075 0 0.425 0.25 0.575 0.75 0.925 1");
    }

    [Fact]
    public async Task BarMark_WithACategoryAsItsY_GoesToTheRight()
    {
        // Act
        var chart = await RenderAsync(Mark<BarMark<Item>>([new(50, "Walk"), new(100, "Run")]));

        // Assert: the first one is at the top, and the values below the bars have the lines.
        chart.Attribute("Marks").ShouldBe("0\nbars\tPrimary\t2\t0 0.075 0.5 0.425 0 0.575 1 0.925");
        chart.Attribute("XLabels").ShouldBe("0\t1\t0\n0.5\t1\t50\n1\t1\t100");
        chart.Attribute("YLabels").ShouldBe("0.25\t0\tWalk\n0.75\t0\tRun");
    }

    [Fact]
    public async Task BarMark_WithItsEnds_GoesFromOneToTheOther()
    {
        // Act
        var phases = await RenderAsync(Mark<BarMark<Item>>(
            [new(_noon, "Light", _noon.AddHours(1)), new(_noon.AddHours(1), "Deep", _noon.AddHours(4))], ("XEnd", (Func<Item, object?>)(item => item.End))));
        var ranges = await RenderAsync(Mark<BarMark<Item>>([new(1, 60, 100), new(2, 50, 90)], ("YEnd", (Func<Item, object?>)(item => item.End))));

        // Assert
        phases.Attribute("Marks").ShouldEndWith("\t0 0.075 0.25 0.425 0.25 0.575 1 0.925");
        ranges.Attribute("Marks").ShouldEndWith("\t0.075 0 0.425 0.6667 0.575 0.1667 0.925 0.8333");
        ranges.Attribute("YLabels").ShouldBe("1\t1\t40\n0.6667\t1\t60\n0.3333\t1\t80\n0\t1\t100");
    }

    [Fact]
    public async Task BarMark_OfDays_HasRoomForEachDay()
    {
        // Arrange
        var monday = new DateOnly(2026, 12, 21);

        // Act
        var chart = await RenderAsync(Mark<BarMark<Item>>([.. Enumerable.Range(0, 7).Select(day => new Item(monday.AddDays(day), day + 1))]));

        // Assert
        var places = chart.Attribute("XLabels")!.Split('\n').Select(line => line.Split('\t')).ToList();
        places.Select(parts => parts[2]).ShouldBe(["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"]);
        Parse(places[0][0]).ShouldBe(1 / 14.0, 0.0001);
        Parse(places[6][0]).ShouldBe(13 / 14.0, 0.0001);
    }

    [Fact]
    public async Task PointMark_IsAPointForEachItem()
    {
        // Act
        var chart = await RenderAsync(Mark<PointMark<Item>>([new(0, 0), new(1, null), new(2, 1)], ("Size", 5.0)));

        // Assert
        chart.Attribute("Marks").ShouldBe("2.5\npoints\tPrimary\t5\t0 1 1 0");
    }

    [Fact]
    public async Task RuleMark_GoesAcrossTheChart_AndIsWithinItsAxis()
    {
        // Act
        var chart = await RenderAsync(builder =>
        {
            Mark<PointMark<Item>>([new(0, 0), new(4, 5)])(builder);
            Rule(("Y", 10), ("Text", "Daily\ngoal"), ("StrokeDashArray", new double[] { 4, 3 }))(builder);
            Rule(("X", 1), ("StrokeThickness", 2.0))(builder);
        });

        // Assert
        chart.Attribute("Marks").ShouldBe(
            "3\npoints\tPrimary\t6\t0 1 1 0.5\nline\tPrimary\t1\t4 3\tpath Nonzero 0 0 1 1 M 0 0 L 1 0\nnote\ty\t0\tDaily goal"
            + "\nline\tPrimary\t2\t\tpath Nonzero 0 0 1 1 M 0.25 0 L 0.25 1");
    }

    [Fact]
    public async Task Chart_WithNothingToShow_HasOnlyItsArea()
    {
        // Act
        var empty = await RenderAsync(_ => { });
        var withoutItems = await RenderAsync(builder =>
        {
            Mark<LineMark<Item>>([])(builder);
            Mark<BarMark<Item>>([])(builder);
            Mark<AreaMark<Item>>([new(null, null)])(builder);
            Rule()(builder);
        });

        // Assert
        empty.Attributes.ShouldBe(new Dictionary<string, string?> { ["Marks"] = "0" }, ignoreOrder: true);
        withoutItems.Attributes.ShouldBe(new Dictionary<string, string?> { ["Marks"] = "1" }, ignoreOrder: true);
    }

    [Fact]
    public async Task Chart_WithOneValue_HasItInTheMiddle()
    {
        // Act
        var chart = await RenderAsync(Mark<PointMark<Item>>([new(_noon, 72)]));

        // Assert
        chart.Attribute("Marks").ShouldEndWith("\t0.5 0.5");
    }

    [Theory]
    [InlineData(0, 100, "0,50,100")]
    [InlineData(97, 168, "80,100,120,140,160,180")]
    [InlineData(0, 15800, "0,5,000,10,000,15,000,20,000")]
    [InlineData(0.1, 0.4, "0.1,0.2,0.3,0.4")]
    [InlineData(-3, 8, "-5,0,5,10")]
    [InlineData(1.02, 1.05, "1.02,1.03,1.04,1.05")]
    public async Task YAxis_HasRoundValues(double lowest, double highest, string labels)
    {
        // Act
        var chart = await RenderAsync(Mark<LineMark<Item>>([new(0, lowest), new(1, highest)]));

        // Assert
        TextsOf(chart, "YLabels").ShouldBe(labels);
    }

    [Theory]
    [InlineData("sk-SK", "0 5\u00a0000 10\u00a0000")]
    [InlineData("en-US", "0 5,000 10,000")]
    public async Task Values_AreWrittenAsInTheUsersLanguage(string culture, string labels)
    {
        // Act
        var chart = await RenderAsync(culture, Mark<LineMark<Item>>([new(0, 0), new(1, 10_000)]));

        // Assert
        TextsOf(chart, "YLabels", ' ').ShouldBe(labels);
    }

    [Theory]
    [InlineData(20 / 60.0, "12:00:00,12:00:05,12:00:10,12:00:15,12:00:20")]
    [InlineData(40, "12:00,12:10,12:20,12:30,12:40")]
    [InlineData(5 * 60, "12:00,14:00,16:00")]
    [InlineData(24 * 60, "12:00,18:00,00:00,06:00,12:00")]
    [InlineData(5 * 24 * 60, "Mon,Tue,Wed,Thu,Fri")]
    [InlineData(21 * 24 * 60, "12/28,01/04,01/11")]
    [InlineData(100 * 24 * 60, "Jan,Feb,Mar,Apr")]
    [InlineData(1000 * 24 * 60, "2027,2028,2029")]
    public async Task XAxis_OfTimes_HasRoundOnes(double minutes, string labels)
    {
        // Act
        var chart = await RenderAsync(Mark<LineMark<Item>>([new(_noon, 0), new(_noon.AddMinutes(minutes), 1)]));

        // Assert
        TextsOf(chart, "XLabels").ShouldBe(labels);
    }

    [Fact]
    public async Task XAxis_OfDates_HasTheirWeeksInTheUsersOrder()
    {
        // Arrange
        var mark = Mark<LineMark<Item>>([new(new DateOnly(2026, 12, 1), 0), new(new DateOnly(2026, 12, 20), 1)]);

        // Act
        var english = await RenderAsync("en-US", mark);
        var slovak = await RenderAsync("sk-SK", mark);
        var swedish = await RenderAsync("sv-SE", mark);

        // Assert
        TextsOf(english, "XLabels").ShouldBe("12/1,12/8,12/15");
        TextsOf(slovak, "XLabels").ShouldBe("1. 12.,8. 12.,15. 12.");
        TextsOf(swedish, "XLabels").ShouldBe("12-01,12-08,12-15");
    }

    [Theory]
    [InlineData(40, "0:00,0:10,0:20,0:30,0:40")]
    [InlineData(1800, "0:00,10:00,20:00,30:00")]
    [InlineData(5400, "0:00,0:30,1:00,1:30")]
    public async Task Axis_OfDurations_IsWrittenAsOnAStopwatch(int seconds, string labels)
    {
        // Act
        var chart = await RenderAsync(Mark<LineMark<Item>>([new(TimeSpan.Zero, 0), new(TimeSpan.FromSeconds(seconds), 1)]));

        // Assert
        TextsOf(chart, "XLabels").ShouldBe(labels);
    }

    [Fact]
    public async Task Axis_OfTimesOfTheDay_IsWrittenAsAClock()
    {
        // Act
        var chart = await RenderAsync(Mark<LineMark<Item>>([new(new TimeOnly(6, 0), 0), new(new TimeOnly(22, 0), 1)]));

        // Assert
        TextsOf(chart, "XLabels").ShouldBe("06:00,12:00,18:00");
    }

    [Fact]
    public async Task Axis_HasTheRangeAndTheFormatOfThePage()
    {
        // Act
        var chart = await RenderAsync(
            Mark<LineMark<Item>>([new(_noon, 60), new(_noon.AddHours(1), 90)]),
            ("YFrom", 40), ("YThrough", 200.0), ("YFormat", "0 bpm"), ("XFrom", _noon.AddHours(-1)), ("XThrough", _noon.AddHours(3)), ("XFormat", "%H"));

        // Assert
        chart.Attribute("Marks").ShouldEndWith("M 0.25 0.875 L 0.5 0.6875");
        TextsOf(chart, "YLabels").ShouldBe("50 bpm,100 bpm,150 bpm,200 bpm");
        TextsOf(chart, "XLabels").ShouldBe("11,12,13,14,15");
    }

    [Fact]
    public async Task Axis_ThatThePageDoesNotShow_IsNotSent()
    {
        // Act
        var chart = await RenderAsync(Mark<LineMark<Item>>([new(0, 0), new(1, 1)]), ("ShowsXAxis", false), ("ShowsYAxis", false));

        // Assert
        chart.Attributes.Keys.ShouldBe(["Marks"]);
    }

    [Fact]
    public async Task DatesAndTimes_ShareAnAxis()
    {
        // Arrange
        var day = DateOnly.FromDateTime(_noon);

        // Act
        var chart = await RenderAsync(builder =>
        {
            Mark<LineMark<Item>>([new(day, 0), new(day.AddDays(1), 1)])(builder);
            Mark<PointMark<Item>>([new(_noon, 0), new(new DateTimeOffset(_noon), 1)])(builder);
        });

        // Assert
        chart.Attribute("Marks").ShouldEndWith("\t0.5 1 0.5 0");
    }

    [Fact]
    public async Task ValuesOfDifferentKinds_OnOneAxis_SayWhatIsWrong()
    {
        // Act
        var error = await FailAsync(builder =>
        {
            builder.OpenComponent<Chart>(0);
            builder.AddComponentParameter(1, nameof(Chart.ChildContent), Mark<LineMark<Item>>([new(0, 0), new("Mon", 1)]));
            builder.CloseComponent();
        });

        // Assert
        error.ShouldBe("The X of a chart's marks has values of different kinds: Mon is of the type System.String, others are numbers.");
    }

    [Fact]
    public async Task Mark_WithoutAChart_SaysWhatItNeeds()
    {
        // Act
        var error = await FailAsync(Mark<LineMark<Item>>([]));

        // Assert
        error.ShouldBe("A LineMark needs a Chart around it.");
    }

    [Fact]
    public async Task Marks_ThatComeAndGo_KeepTheOrderOfThePage()
    {
        // Arrange
        await using var app = WatchiousApp.CreateBuilder().UseWatchiousApp<ChartPage>().Build();
        var host = new RecordingHost();
        await app.StartAsync(host);
        var before = ColorsOf(host);

        // Act
        await ClickAsync(app, host.Button("Show"));
        var shown = ColorsOf(host);
        await ClickAsync(app, host.Button("Swap"));
        await ClickAsync(app, host.Button("Show"));
        var hidden = ColorsOf(host);

        // Assert
        host.Errors.ShouldBeEmpty();
        before.ShouldBe(["#FF0000FF", "#0000FFFF"]);
        shown.ShouldBe(["#FF0000FF", "#00FF00FF", "#0000FFFF"]);
        hidden.ShouldBe(["#0000FFFF", "#FF0000FF"]);
    }

    [Fact]
    public async Task ItemsThatChange_MoveTheChart()
    {
        // Arrange
        await using var app = WatchiousApp.CreateBuilder().UseWatchiousApp<ChartPage>().Build();
        var host = new RecordingHost();
        await app.StartAsync(host);

        // Act
        await ClickAsync(app, host.Button("Add"));

        // Assert
        host.Read(tree => tree.Single("Chart").Attributes["Marks"])!.ShouldContain("M 0 1 L 0.5 0.5 L 1 0");
    }

    private static Task ClickAsync(WatchiousApp app, UiNode button)
    {
        return app.DispatchEventAsync(button.Events["click"], "click", null);
    }

    private static List<string> ColorsOf(RecordingHost host)
    {
        return [.. host.Read(tree => tree.Single("Chart").Attributes["Marks"])!.Split('\n')[1..].Select(line => line.Split('\t')[1])];
    }

    private static string TextsOf(UiNode chart, string labels, char separator = ',')
    {
        return string.Join(separator, chart.Attribute(labels)!.Split('\n').Select(line => line.Split('\t')[2]));
    }

    private static double Parse(string number)
    {
        return double.Parse(number, CultureInfo.InvariantCulture);
    }

    private static RenderFragment Mark<TMark>(IReadOnlyList<Item> items, params (string Name, object Value)[] parameters)
        where TMark : ItemsMark<Item>
    {
        return builder =>
        {
            builder.OpenComponent<TMark>(0);
            builder.AddComponentParameter(1, nameof(ItemsMark<>.Items), items);
            builder.AddComponentParameter(2, nameof(ItemsMark<>.X), (Func<Item, object?>)(item => item.X));
            builder.AddComponentParameter(3, nameof(ItemsMark<>.Y), (Func<Item, object?>)(item => item.Y));
            builder.AddMultipleAttributes(4, parameters.Select(parameter => KeyValuePair.Create(parameter.Name, parameter.Value)));
            builder.CloseComponent();
        };
    }

    private static RenderFragment Rule(params (string Name, object Value)[] parameters)
    {
        return builder =>
        {
            builder.OpenComponent<RuleMark>(0);
            builder.AddMultipleAttributes(1, parameters.Select(parameter => KeyValuePair.Create(parameter.Name, parameter.Value)));
            builder.CloseComponent();
        };
    }

    private static Task<UiNode> RenderAsync(RenderFragment marks, params (string Name, object Value)[] parameters)
    {
        return RenderAsync("", marks, parameters);
    }

    // The values are written as the culture has them, which isn't the same on every computer.
    private static async Task<UiNode> RenderAsync(string culture, RenderFragment marks, params (string Name, object Value)[] parameters)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        var all = parameters.ToDictionary(parameter => parameter.Name, object? (parameter) => parameter.Value);
        all[nameof(Chart.ChildContent)] = marks;
        return await SingleControl.RenderAsync(typeof(Chart), all);
    }

    private static async Task<string> FailAsync(RenderFragment content)
    {
        var errors = new RecordingErrorHandler();
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<FragmentPage>();
        builder.Services.AddSingleton(content);
        builder.Services.AddSingleton<IWatchiousErrorHandler>(errors);
        await using var app = builder.Build();
        await app.StartAsync(new RecordingHost());
        return errors.Exceptions.ShouldHaveSingleItem().Message;
    }

    private sealed record Item(object? X, object? Y, object? End = null);
}
