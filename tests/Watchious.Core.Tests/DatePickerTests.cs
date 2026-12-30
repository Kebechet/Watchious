using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

public class DatePickerTests
{
    [Fact]
    public async Task DatePicker_WithoutADate_ShowsToday()
    {
        // Arrange
        var before = DateOnly.FromDateTime(DateTime.Today);

        // Act
        var picker = await SingleControl.RenderAsync(typeof(DatePicker), []);

        // Assert
        var after = DateOnly.FromDateTime(DateTime.Today);
        picker.Attribute("Date").ShouldBeOneOf(before.ToString("O"), after.ToString("O"));
        picker.Attribute("MinimumDate").ShouldBe("1900-01-01");
        picker.Attribute("MaximumDate").ShouldBe("2100-12-31");
    }

    [Theory]
    [InlineData(DurationUnits.HoursMinutesSeconds, 400_000, "359999")]
    [InlineData(DurationUnits.HoursMinutes, 400_000, "359940")]
    [InlineData(DurationUnits.MinutesSeconds, 100_000, "3599")]
    [InlineData(DurationUnits.MinutesSeconds, -5, "0")]
    [InlineData(DurationUnits.MinutesSeconds, 90.7, "90")]
    public async Task Duration_ThatTheUnitsCannotShow_IsTheNearestOne(DurationUnits units, double seconds, string expected)
    {
        // Act
        var picker = await SingleControl.RenderAsync(typeof(DurationPicker), new Dictionary<string, object?>
        {
            [nameof(DurationPicker.Units)] = units,
            [nameof(DurationPicker.Duration)] = TimeSpan.FromSeconds(seconds),
        });

        // Assert
        picker.Attribute("Duration").ShouldBe(expected);
    }

    [Fact]
    public async Task Pickers_GiveThePageWhatTheUserChooses()
    {
        // Arrange
        await using var watch = await StartAsync();

        // Act
        await watch.Find<DatePicker>("Race day").SelectAsync(new DateOnly(2026, 11, 21));
        await watch.Find<TimePicker>("Wake up").SelectAsync(new TimeOnly(18, 5));
        await watch.Find<TimePicker>("Start").SelectAsync(new TimeOnly(9, 5, 30));
        await watch.Find<DurationPicker>("Pause").SelectAsync(TimeSpan.FromSeconds(45));
        await watch.Find<DurationPicker>("Nap").SelectAsync(TimeSpan.FromHours(1.5));

        // Assert
        watch.Find<Label>("2026-11-21 18:05:00 09:05:30 00:00:45 01:30:00").ShouldNotBeNull();
        watch.Find<DatePicker>("Race day").Date.ShouldBe(new DateOnly(2026, 11, 21));
        watch.Find<TimePicker>("Start").Time.ShouldBe(new TimeOnly(9, 5, 30));
        watch.Find<DurationPicker>("Nap").Duration.ShouldBe(TimeSpan.FromMinutes(90));
    }

    // What the user can't choose on the watch either.
    [Fact]
    public async Task SelectAsync_OutsideOfThePicker_Throws()
    {
        // Arrange
        await using var watch = await StartAsync();

        // Act
        var tooLate = () => watch.Find<DatePicker>("Race day").SelectAsync(new DateOnly(2027, 1, 1));
        var withSeconds = () => watch.Find<TimePicker>("Wake up").SelectAsync(new TimeOnly(6, 45, 1));
        var tooLong = () => watch.Find<DurationPicker>("Pause").SelectAsync(TimeSpan.FromHours(1));
        var tooExact = () => watch.Find<DurationPicker>("Nap").SelectAsync(TimeSpan.FromSeconds(90));

        // Assert
        (await tooLate.ShouldThrowAsync<ArgumentOutOfRangeException>()).Message.ShouldContain("goes from 2026-01-01 to 2026-12-31");
        (await withSeconds.ShouldThrowAsync<ArgumentException>()).Message.ShouldContain("ShowsSeconds");
        (await tooLong.ShouldThrowAsync<ArgumentOutOfRangeException>()).Message.ShouldContain("MinutesSeconds");
        (await tooExact.ShouldThrowAsync<ArgumentOutOfRangeException>()).Message.ShouldContain("HoursMinutes");
    }

    [Theory]
    [InlineData(typeof(DatePicker), "2101-01-01")]
    [InlineData(typeof(DatePicker), "")]
    [InlineData(typeof(TimePicker), "24:00:00")]
    [InlineData(typeof(DurationPicker), "360000")]
    [InlineData(typeof(DurationPicker), "-1")]
    public async Task Answer_ThatIsNoValue_IsLeftOut(Type type, string answer)
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = WatchiousApp.CreateBuilder().UseWatchiousApp<DatePickersPage>().Build();
        await app.StartAsync(host);
        var picker = host.LastTree.Descendants().First(node => node.Type == type.Name);
        var batches = host.Batches.Count;

        // Act
        await app.DispatchEventAsync(picker.Events["selected"], "selected", answer);

        // Assert
        host.Batches.Count.ShouldBe(batches);
    }

    [Theory]
    [InlineData("wearos", 1, "Race day:May 3, 2026|Wake up:6:45 AM|Start:9:05:30 AM|10:00 PM:")]
    [InlineData("watchos", 2, "Race day:May 21, 2027|Wake up:6:05 PM|Start:9:05 AM|10:00 PM:")]
    public void Preview_WritesDatesAndTimesInTheAppsLanguage(string platform, int steps, string expected)
    {
        // Act
        using var page = PreviewPage.OpenGolden(platform, "date-pickers", steps);

        // Assert
        page.Evaluate("[...nodes.values()].filter((node) => ['DatePicker', 'TimePicker'].includes(node.type))"
            + ".map((node) => `${node.element.text.textContent}:${node.element.setting.textContent}`).join('|')")
            .ShouldBe(expected);
    }

    [Fact]
    public async Task SampleAlarm_IsSetToAnotherTime()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/alarms", Language = "sk" });
        await watch.Find<CheckBox>("6:45").TapAsync();

        // Act
        await watch.Find<TimePicker>("Time").SelectAsync(new TimeOnly(18, 5));
        await watch.WaitUntilAsync(() => watch.Title == "18:05", TestContext.Current.CancellationToken);
        await watch.GoBackAsync();

        // Assert
        (await watch.WaitForAsync<CheckBox>("18:05", cancellationToken: TestContext.Current.CancellationToken)).IsChecked.ShouldBeTrue();
    }

    private static Task<TestWatch> StartAsync()
    {
        return TestWatch.StartAsync(() => WatchiousApp.CreateBuilder().UseWatchiousApp<DatePickersPage>().Build());
    }
}
