using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Glance;
using Watchious.Hosting;
using Watchious.Navigation;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class GlanceCardTests
{
    // As ManualClock's.
    private static readonly DateTimeOffset Now = new(2026, 11, 24, 18, 0, 0, TimeSpan.Zero);

    // CardTileTest.kt, GlancePictures.swift and PreviewGlanceTests.cs read the file.
    [Fact]
    public async Task WhatTheWatchesRead_IsTheRecordedOne()
    {
        // Arrange
        GlanceCard[] cards =
        [
            new("Steps"),
            new("Steps")
            {
                Start = Now.AddMinutes(1),
                Icon = Icon.Walk,
                Value = 6240,
                Through = 10_000,
                ValueText = "6,240",
                Body = "of 10,000",
                Buttons =
                [
                    new GlanceButton("Walk", "/walk") { Icon = Icon.Play },
                    new GlanceButton("Week", "/week") { MaterialIcon = "BarChart", AppleSymbol = "chart.bar.fill" },
                ],
                Description = "6,240 of 10,000 steps",
                Route = "/steps/6240",
                RelevantWhen =
                [
                    GlanceRelevance.Between(Now.AddMinutes(-20), Now.AddMinutes(1), GlancePriority.High),
                    GlanceRelevance.Between(Now.AddMinutes(1), Now.AddMinutes(30)),
                    GlanceRelevance.Between(Now.AddHours(1), Now.AddHours(1), GlancePriority.Low),
                    GlanceRelevance.Near(new Location(48.1435, 17.1077), meters: 150),
                    GlanceRelevance.AtHome,
                    GlanceRelevance.AtWork,
                    GlanceRelevance.AtSchool,
                    GlanceRelevance.DuringCommute,
                ],
            },
            new("Break")
            {
                Start = Now.AddMinutes(2),
                Icon = Icon.Timer,
                AppleSymbol = "cup.and.saucer.fill",
                MaterialIcon = "FreeBreakfast",
                Body = GlanceText.Countdown(Now.AddMinutes(-1), "Back in {0}"),
                Buttons = [new GlanceButton("End it", "/break")],
                RelevantWhen =
                [
                    // As the card before has it.
                    GlanceRelevance.AtHome,
                    GlanceRelevance.AtWakeUp,
                    GlanceRelevance.AtBedtime,
                    GlanceRelevance.DuringWorkout,
                    GlanceRelevance.WithHeadphones,
                ],
            },
            new("Žilina")
            {
                Start = Now.AddMinutes(3),
                Rows =
                [
                    new GlanceRow("Today") { Value = "21°", Icon = Icon.Sun },
                    new GlanceRow("Tomorrow, a storm in the evening") { Value = "17°", Icon = Icon.Bolt },
                    new GlanceRow("Sunset") { Value = GlanceText.Elapsed(Now.AddMinutes(-90)), Image = "logo" },
                ],
            },
            new("Weather")
            {
                Start = Now.AddMinutes(4),
                Image = "logo",
                Body = "Sunny, in the evening rain and a strong wind from the north, with up to 60 km/h",
            },
            new("Heart rate")
            {
                Start = Now.AddMinutes(5),
                Value = 72,
                From = 40,
                Through = 200,
                ValueText = "72",
                Buttons = [new GlanceButton("Measure", "/heart") { Icon = Icon.Heart }],
            },
        ];

        // Act and assert
        await GlanceFakes.CompareWithRecordedAsync("cards.json", GlanceCardData.Create("1.0 (1) en-US", cards, Now).ToJson());
    }

    [Fact]
    public async Task Update_GivesTheWatchTheProvidersCards()
    {
        // Arrange
        var watch = new FakeGlanceSurface();
        await using var services = CreateServices("steps", new GlanceCard("Steps") { Route = "/steps" }, new GlanceCard("Later") { Start = Now.AddHours(1) });
        using var cards = new GlanceCards(services, watch, declaredIds: ["steps"]);

        // Act
        await cards.UpdateAsync("steps", TestContext.Current.CancellationToken);

        // Assert
        var data = GlanceCardData.Read(watch.Shown["steps"])!;
        data.Entries.Select(card => card.Title.Text).ShouldBe(["Steps", "Later"]);
        data.Entries[0].Route.ShouldBe("/steps");
        data.Entries[1].Start.ShouldBe(Now.AddHours(1).ToUnixTimeMilliseconds());
    }

    [Fact]
    public void Relevances_AreTheShownCardsOnly_EachOnce()
    {
        // Arrange
        GlanceCard[] cards =
        [
            new("Over") { Start = Now.AddHours(-2), RelevantWhen = [GlanceRelevance.WithHeadphones] },
            new("Now") { Start = Now.AddHours(-1), RelevantWhen = [GlanceRelevance.AtWork, GlanceRelevance.Near(new Location(1, 2), meters: 3)] },
            new("Later") { Start = Now.AddHours(1), RelevantWhen = [GlanceRelevance.Near(new Location(1, 2), meters: 3), GlanceRelevance.AtHome] },
        ];

        // Act
        var relevances = GlanceCardData.Create("", cards, Now).RelevantWhen!;

        // Assert
        relevances.Select(relevance => relevance.Kind).ShouldBe(["work", "place", "home"]);
    }

    [Fact]
    public void Relevance_ThatNoWatchCanHave_IsRefused()
    {
        // Act and assert
        Should.Throw<ArgumentOutOfRangeException>(() => GlanceRelevance.Between(Now, Now.AddSeconds(-1))).ParamName.ShouldBe("end");
        Should.Throw<ArgumentOutOfRangeException>(() => GlanceRelevance.Near(new Location(90.1, 0), meters: 1)).ParamName.ShouldBe("location");
        Should.Throw<ArgumentOutOfRangeException>(() => GlanceRelevance.Near(new Location(0, -180.1), meters: 1)).ParamName.ShouldBe("location");
        Should.Throw<ArgumentOutOfRangeException>(() => GlanceRelevance.Near(new Location(double.NaN, 0), meters: 1)).ParamName.ShouldBe("location");
        Should.Throw<ArgumentOutOfRangeException>(() => GlanceRelevance.Near(new Location(0, 0), meters: 0)).ParamName.ShouldBe("meters");
        Should.Throw<ArgumentOutOfRangeException>(() => GlanceRelevance.Near(new Location(0, 0), double.PositiveInfinity)).ParamName.ShouldBe("meters");
        GlanceRelevance.Near(new Location(-90, 180), meters: 0.5).Meters.ShouldBe(0.5);
    }

    [Theory]
    [InlineData("rows", "has 4 rows. A card has room for 3.")]
    [InlineData("buttons", "has 3 buttons. A card has room for 2.")]
    [InlineData("rows and body", "has Rows and a Body or a Value. A card shows only one of them.")]
    [InlineData("rows and value", "has Rows and a Body or a Value. A card shows only one of them.")]
    [InlineData("text without a value", "has a ValueText without a Value. A text without a ring is the card's Body.")]
    [InlineData("empty range", "needs a Value that is a number, and a Through that is greater than From.")]
    [InlineData("no number", "needs a Value that is a number, and a Through that is greater than From.")]
    public async Task CardThatTheWatchesCannotShow_IsRefused(string what, string problem)
    {
        // Arrange
        var row = new GlanceRow("Row");
        var button = new GlanceButton("Button", "/");
        var card = new GlanceCard("Steps");
        card = what switch
        {
            "rows" => card with { Rows = [row, row, row, row] },
            "buttons" => card with { Buttons = [button, button, button] },
            "rows and body" => card with { Rows = [row], Body = "Body" },
            "rows and value" => card with { Rows = [row], Value = 0.5 },
            "text without a value" => card with { ValueText = "12" },
            "empty range" => card with { Value = 0.5, Through = 0 },
            _ => card with { Value = double.NaN },
        };
        var watch = new FakeGlanceSurface();
        await using var services = CreateServices("steps", card);
        using var cards = new GlanceCards(services, watch, declaredIds: null);

        // Act
        var update = () => cards.UpdateAsync("steps", TestContext.Current.CancellationToken);

        // Assert
        (await update.ShouldThrowAsync<InvalidOperationException>()).Message.ShouldBe($"The card \"steps\" {problem}");
        watch.Shown.ShouldBeEmpty();
    }

    [Fact]
    public async Task Start_WithoutAProviderForACardOfTheProject_SaysWhatIsMissing()
    {
        // Arrange
        await using var services = CreateServices("steps");
        using var cards = new GlanceCards(services, new FakeGlanceSurface(), declaredIds: ["steps", "week"]);

        // Act
        var start = () => cards.StartAsync(TestContext.Current.CancellationToken);
        var update = () => cards.UpdateAsync("week", TestContext.Current.CancellationToken);

        // Assert
        (await start.ShouldThrowAsync<InvalidOperationException>()).Message.ShouldContain("the card \"week\"");
        (await update.ShouldThrowAsync<ArgumentException>()).Message.ShouldContain("Call builder.AddGlanceCard<...>(\"week\").");
    }

    [Fact]
    public void AddGlanceCard_WithTheIdOfAComplication_IsACardOfItsOwn()
    {
        // Arrange
        var builder = WatchiousApp.CreateBuilder();
        builder.AddComplication<StepsComplication>("steps");

        // Act
        builder.AddGlanceCard<StepsCard>("steps");

        // Assert
        Should.Throw<ArgumentException>(() => builder.AddGlanceCard<StepsCard>("steps")).Message.ShouldContain("two cards with the id \"steps\"");
    }

    [Fact]
    public async Task Sample_ShowsItsTapsOnItsCard_AndDuringABreakWhatIsLeft()
    {
        // Arrange
        var watchFace = new FakeWatchFace();
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions
        {
            ConfigureServices = services => services.AddSingleton<ISimulatedWatchFace>(watchFace),
        });

        // Act
        await watch.Find<Button>("+1").TapAsync();
        await GlanceFakes.WaitUntilAsync(() => ReadCards()?[0].ValueText?.Text == "1");
        var taps = ReadCards()!;
        var withoutABreak = GlanceCardData.Read(watchFace.Cards[TodayCard.Id])!;
        await watch.Services.GetRequiredService<INavigation>().GoToAsync("/break");
        await (await watch.WaitForAsync<Button>("5 min", cancellationToken: TestContext.Current.CancellationToken)).TapAsync();
        await GlanceFakes.WaitUntilAsync(() => ReadCards()?.Count == 2);
        var pause = ReadCards()!;
        var relevance = GlanceCardData.Read(watchFace.Cards[TodayCard.Id])!.RelevantWhen.ShouldNotBeNull().ShouldHaveSingleItem();

        // Assert
        taps.Single().Body!.Text.ShouldBe("of 20");
        taps[0].Buttons!.Select(button => button.Route).ShouldBe(["/summary/1", "/break"]);
        pause[0].Title.Text.ShouldBe("Break");
        pause[0].Body!.End.ShouldBe(pause[1].Start);
        withoutABreak.RelevantWhen.ShouldBeNull();
        relevance.Kind.ShouldBe("time");
        relevance.Priority.ShouldBe("high");
        relevance.End.ShouldBe(pause[1].Start);
        pause[1].ValueText!.Text.ShouldBe("1");

        IReadOnlyList<GlanceDataCard>? ReadCards()
        {
            return GlanceCardData.Read(watchFace.Cards.GetValueOrDefault(TodayCard.Id))?.Entries;
        }
    }

    private static ServiceProvider CreateServices(string id, params GlanceCard[] cards)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IAppInfo>(new FakeGlanceAppInfo());
        services.AddSingleton<TimeProvider>(new ManualClock());
        services.AddSingleton(TestWatchEvents.Unguarded);
        services.AddSingleton(new GlanceCardRegistration(id, _ => new Provider(cards)));
        return services.BuildServiceProvider();
    }

    private sealed class Provider(IReadOnlyList<GlanceCard> cards) : IGlanceCardProvider
    {
        public Task<IReadOnlyList<GlanceCard>> GetCardsAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult(cards);
        }
    }

    private sealed class StepsCard : IGlanceCardProvider
    {
        public Task<IReadOnlyList<GlanceCard>> GetCardsAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<GlanceCard>>([]);
        }
    }

    private sealed class StepsComplication : IComplicationProvider
    {
        public Task<IReadOnlyList<ComplicationEntry>> GetEntriesAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<ComplicationEntry>>([]);
        }
    }
}
