using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

// The texts and rings that the watch updates by itself (https://github.com/Kebechet/Watchious/issues/121).
public class SelfUpdatingTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 24, 19, 0, 0, TimeSpan.FromHours(1));
    private const string StartInMilliseconds = "1795543200000";
    private const string FiveMinutesLater = "1795543500000";

    [Fact]
    public async Task Label_SendsItsDateInPlaceOfTheContent()
    {
        // Act
        var label = await SingleControl.RenderAsync(typeof(Label), new Dictionary<string, object?>
        {
            [nameof(Label.Date)] = Start,
            [nameof(Label.DateStyle)] = DateStyle.Relative,
            [nameof(Label.ChildContent)] = (RenderFragment)(builder => builder.AddContent(0, "Never")),
        });

        // Assert
        label.Attribute("Date").ShouldBe(StartInMilliseconds);
        label.Attribute("DateStyle").ShouldBe("Relative");
        label.Content.ShouldBeEmpty();
    }

    [Fact]
    public async Task Label_WithoutADate_ShowsItsContent()
    {
        // Act
        var label = await SingleControl.RenderAsync(typeof(Label), new Dictionary<string, object?>
        {
            [nameof(Label.Date)] = null,
            [nameof(Label.DateStyle)] = DateStyle.Timer,
            [nameof(Label.ChildContent)] = (RenderFragment)(builder => builder.AddContent(0, "Not started")),
        });

        // Assert
        label.Content.ShouldBe("Not started");
        label.Attributes.ShouldNotContainKey("DateStyle");
    }

    [Theory]
    [InlineData(typeof(Label))]
    [InlineData(typeof(ProgressView))]
    public async Task Timer_SendsItsStartAndEnd(Type control)
    {
        // Act
        var countdown = await SingleControl.RenderAsync(control, Timer(Start, Start.AddMinutes(5)));
        var stopwatch = await SingleControl.RenderAsync(control, Timer(Start, Start.AddMinutes(5), countsDown: false));

        // Assert
        countdown.Attribute("TimerStart").ShouldBe(StartInMilliseconds);
        countdown.Attribute("TimerEnd").ShouldBe(FiveMinutesLater);
        countdown.Attributes.ShouldNotContainKey("CountsDown");
        stopwatch.Attribute("CountsDown").ShouldBe("false");
    }

    // SwiftUI stops the app over a range that ends before it starts.
    [Fact]
    public async Task Timer_ThatEndsBeforeItsStart_EndsAtItsStart()
    {
        // Act
        var label = await SingleControl.RenderAsync(typeof(Label), Timer(Start, Start.AddMinutes(-5)));

        // Assert
        label.Attribute("TimerEnd").ShouldBe(StartInMilliseconds);
    }

    [Fact]
    public async Task ProgressView_WithATimer_LeavesTheValueOut()
    {
        // Arrange
        var parameters = Timer(Start, Start.AddMinutes(5));
        parameters[nameof(ProgressView.Value)] = 0.5;

        // Act
        var progressView = await SingleControl.RenderAsync(typeof(ProgressView), parameters);

        // Assert
        progressView.Attributes.ShouldNotContainKey("Value");
    }

    [Theory]
    [InlineData(nameof(Label.TimerStart))]
    [InlineData(nameof(Label.TimerEnd))]
    public async Task Timer_WithoutStartOrEnd_IsTheErrorOfThePage(string onlyParameter)
    {
        // Arrange
        var errors = new RecordingErrorHandler();
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<FragmentPage>();
        builder.Services.AddSingleton<IWatchiousErrorHandler>(errors);
        builder.Services.AddSingleton<RenderFragment>(content =>
        {
            content.OpenComponent<Label>(0);
            content.AddComponentParameter(1, onlyParameter, Start);
            content.CloseComponent();
        });
        await using var app = builder.Build();

        // Act
        await app.StartAsync(new RecordingHost());

        // Assert
        errors.Exceptions.ShouldHaveSingleItem().Message.ShouldContain("both a TimerStart and a TimerEnd");
    }

    [Fact]
    public async Task PageThatIsDrawnAgain_SendsNothingForTheSameDates()
    {
        // Arrange
        var state = new GoldenState();
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<GoldenTimersPage>();
        builder.Services.AddSingleton(state);
        await using var app = builder.Build();
        var host = new RecordingHost();
        await app.StartAsync(host);
        var batches = host.Batches;

        // Act
        await state.RefreshAsync();

        // Assert
        host.Batches.ShouldBe(batches);
    }

    [Theory]
    [InlineData(0, false, "3 min 23 sec|+3 minutes|3:23")]
    [InlineData(1, false, "2 hr 23 min|\u22122 hours|2:23:00")]
    [InlineData(2, false, "1 mo 9 days|+1 month|962:00:00")]
    [InlineData(3, false, "4:37")]
    [InlineData(4, false, "0:23")]
    [InlineData(0, true, "3 min|+3 minutes|3:--")]
    [InlineData(1, true, "2 hr 23 min|\u22122 hours|2:23:--")]
    [InlineData(3, true, "4:--")]
    public void Preview_WritesTheTextsItself(int step, bool isAmbient, string expected)
    {
        // Arrange
        using var page = new PreviewPage("wearos");
        foreach (var batch in GoldenFile.Parse(GoldenFile.Read("timers")).Take(step + 1))
        {
            page.Apply(batch.Patches).ShouldBeNull();
        }

        // Act
        var texts = page.LabelTexts(GoldenTimersPage.Now, isAmbient);

        // Assert
        texts.ShouldBe(expected);
    }

    private static Dictionary<string, object?> Timer(DateTimeOffset start, DateTimeOffset end, bool countsDown = true)
    {
        return new Dictionary<string, object?>
        {
            [nameof(Label.TimerStart)] = start,
            [nameof(Label.TimerEnd)] = end,
            [nameof(Label.CountsDown)] = countsDown,
        };
    }
}
