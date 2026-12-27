using Shouldly;
using Watchious.Essentials;
using Watchious.Health;
using Xunit;

namespace Watchious.Core.Tests;

public class DailyTotalsTests
{
    private static readonly DateOnly Today = new(2026, 11, 24);

    private readonly FakeHealthBackend _backend = new();
    private readonly FakeAppLifecycle _lifecycle = new();
    private readonly ManualClock _clock = new();
    private readonly List<DailyTotals> _received = [];

    [Fact]
    public async Task TotalsReceived_PutsTogetherWhatTheWatchTellsOneByOne()
    {
        // Arrange
        using var today = CreateService();

        // Act
        await today.Start([DailyTotal.Steps, DailyTotal.Distance]);
        _backend.Today.Send(Today, DailyTotal.Steps, 1_200);
        _backend.Today.Send(Today, DailyTotal.Distance, 850.5);
        _backend.Today.Send(Today, DailyTotal.Steps, 1_210);

        // Assert
        _received.ShouldBe(
        [
            new DailyTotals { Day = Today, Steps = 1_200 },
            new DailyTotals { Day = Today, Steps = 1_200, Distance = 850.5 },
            new DailyTotals { Day = Today, Steps = 1_210, Distance = 850.5 },
        ]);
    }

    [Fact]
    public async Task TotalsReceived_WithTheSameValues_IsNotRaisedAgain()
    {
        // Arrange
        using var today = CreateService();
        await today.Start([DailyTotal.Steps]);

        // Act
        _backend.Today.Send(Today, DailyTotal.Steps, 1_200);
        _backend.Today.Send(Today, DailyTotal.Steps, 1_200);

        // Assert
        _received.Count.ShouldBe(1);
    }

    [Fact]
    public async Task TotalsReceived_AfterMidnight_StartsAgain()
    {
        // Arrange
        using var today = CreateService();
        await today.Start([DailyTotal.Steps, DailyTotal.Distance]);
        _backend.Today.Send(Today, DailyTotal.Steps, 9_000);
        _backend.Today.Send(Today, DailyTotal.Distance, 6_000);

        // Act
        _backend.Today.Send(Today.AddDays(1), DailyTotal.Steps, 3);
        _backend.Today.Send(Today, DailyTotal.Distance, 6_010);

        // Assert
        _received[^1].ShouldBe(new DailyTotals { Day = Today.AddDays(1), Steps = 3 });
    }

    [Fact]
    public async Task OffTheScreen_TheWatchTellsNothing()
    {
        // Arrange
        using var today = CreateService();
        await today.Start([DailyTotal.Steps]);

        // Act
        _lifecycle.ChangeTo(AppState.Background);
        var isMonitoringInBackground = today.IsMonitoring;
        _lifecycle.ChangeTo(AppState.Active);

        // Assert
        isMonitoringInBackground.ShouldBeTrue();
        _backend.Today.Calls.ShouldBe(["start Steps", "stop", "start Steps"]);
    }

    [Fact]
    public async Task Dispose_StopsTheWatchAndItsEvents()
    {
        // Arrange
        var today = CreateService();
        await today.Start([DailyTotal.Steps]);

        // Act
        today.Dispose();
        _backend.Today.Send(Today, DailyTotal.Steps, 1_200);
        _lifecycle.ChangeTo(AppState.Background);
        _lifecycle.ChangeTo(AppState.Active);

        // Assert
        _backend.Today.Calls.ShouldBe(["start Steps", "stop"]);
        _received.ShouldBeEmpty();
    }

    [Fact]
    public async Task Start_LeavesOutWhatTheWatchDoesNotCount()
    {
        // Arrange
        _backend.Today.Supported = [DailyTotal.Steps, DailyTotal.EnergyBurned];
        using var today = CreateService();

        // Act
        await today.Start([DailyTotal.Steps, DailyTotal.FloorsClimbed]);

        // Assert
        _backend.Today.Calls.ShouldBe(["start Steps"]);
    }

    [Fact]
    public async Task Start_WithNothingThatTheWatchCounts_Throws()
    {
        // Arrange
        _backend.Today.Supported = [DailyTotal.Steps];
        using var today = CreateService();

        // Act
        var start = () => today.Start([DailyTotal.FloorsClimbed]);

        // Assert
        await start.ShouldThrowAsync<FeatureNotSupportedException>();
        today.IsMonitoring.ShouldBeFalse();
    }

    [Fact]
    public async Task Start_ThatFails_IsNotMonitoring()
    {
        // Arrange
        _backend.Today.StartError = new PermissionException("Not allowed.");
        using var today = CreateService();

        // Act
        var start = () => today.Start([DailyTotal.Steps]);

        // Assert
        await start.ShouldThrowAsync<PermissionException>();
        today.IsMonitoring.ShouldBeFalse();
    }

    [Fact]
    public async Task Get_WaitsForEachTotalAndStops()
    {
        // Arrange
        _backend.Today.FirstReadings.Add(new DailyTotalsReading(Today, DailyTotal.Steps, 1_200));
        _backend.Today.FirstReadings.Add(new DailyTotalsReading(Today, DailyTotal.FloorsClimbed, double.NaN));
        using var today = CreateService();

        // Act
        var totals = await today.Get([DailyTotal.Steps, DailyTotal.FloorsClimbed]);

        // Assert
        totals.ShouldBe(new DailyTotals { Day = Today, Steps = 1_200 });
        _backend.Today.Calls.ShouldBe(["start Steps, FloorsClimbed", "stop"]);
        _received.ShouldBeEmpty();
    }

    [Fact]
    public async Task Get_FromAWatchThatDoesNotAnswer_EndsWithoutValues()
    {
        // Arrange
        using var today = CreateService();

        // Act
        var get = today.Get([DailyTotal.Steps]);
        _clock.Advance(today.AnswerTime);
        var totals = await get.WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

        // Assert
        totals.ShouldBe(new DailyTotals { Day = DateOnly.FromDateTime(_clock.GetLocalNow().DateTime) });
        _backend.Today.Calls.ShouldBe(["start Steps", "stop"]);
    }

    // The watch has room for one request only.
    [Fact]
    public async Task Get_WhileMonitoring_GoesOnMonitoring()
    {
        // Arrange
        using var today = CreateService();
        await today.Start([DailyTotal.Steps]);
        _backend.Today.FirstReadings.Add(new DailyTotalsReading(Today, DailyTotal.Distance, 850));

        // Act
        var totals = await today.Get([DailyTotal.Distance]);

        // Assert
        totals.Distance.ShouldBe(850);
        _backend.Today.Calls.ShouldBe(["start Steps", "stop", "start Distance", "stop", "start Steps"]);
        today.IsMonitoring.ShouldBeTrue();
    }

    private DailyTotalsService CreateService()
    {
        var service = new DailyTotalsService(_backend, _lifecycle, TestWatchEvents.Unguarded, _clock);
        service.TotalsReceived += (_, totals) => _received.Add(totals);
        return service;
    }
}
