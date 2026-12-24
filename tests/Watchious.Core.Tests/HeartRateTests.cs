using Kebechet.Types.Health.Constants;
using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Models;
using Kebechet.Types.Health.Models.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Essentials;
using Watchious.Health;
using Watchious.Hosting;
using Watchious.Navigation;
using Xunit;

namespace Watchious.Core.Tests;

public class HeartRateTests
{
    private readonly FakeHealthBackend _backend = new();
    private readonly FakeAppLifecycle _lifecycle = new();
    private readonly List<HeartRateReading> _received = [];

    [Fact]
    public async Task Start_RaisesEachReadingUntilStop()
    {
        // Arrange
        using var health = CreateHealth();
        health.HeartRate.HeartRateReceived += OnHeartRate;
        var recordedAt = new DateTimeOffset(2026, 12, 24, 8, 15, 0, TimeSpan.Zero);

        // Act
        await health.HeartRate.Start();
        var isMonitoring = health.HeartRate.IsMonitoring;
        _backend.HeartRate.Send(58, isLive: false, recordedAt);
        _backend.HeartRate.Send(61);
        await health.HeartRate.Stop();
        _backend.HeartRate.Send(99);
        health.HeartRate.HeartRateReceived -= OnHeartRate;

        // Assert
        isMonitoring.ShouldBeTrue();
        health.HeartRate.IsMonitoring.ShouldBeFalse();
        _received.Select(reading => (reading.HeartRate.BeatsPerMinute, reading.IsLive)).ShouldBe([(58, false), (61, true)]);
        _received[0].HeartRate.Timestamp.ShouldBe(recordedAt);
        _received[0].HeartRate.Unit.ShouldBe(Units.BeatsPerMinute);
        _received[0].HeartRate.DataSdk.ShouldBe(HealthDataSdk.GoogleHealthServices);
        _received[0].HeartRate.DataOrigin.ShouldBe("com.kebechet.watch");
    }

    [Fact]
    public async Task Start_WhileMonitoring_ThrowsAndGoesOn()
    {
        // Arrange
        using var health = CreateHealth();
        await health.HeartRate.Start();

        // Act
        await Should.ThrowAsync<InvalidOperationException>(health.HeartRate.Start);

        // Assert
        health.HeartRate.IsMonitoring.ShouldBeTrue();
        _backend.HeartRate.Calls.ShouldBe(["start"]);
    }

    [Fact]
    public async Task Start_WithoutThePermission_ThrowsAndCanStartLater()
    {
        // Arrange
        using var health = CreateHealth();
        _backend.HeartRate.StartError = new PermissionException("Not allowed.");

        // Act
        await Should.ThrowAsync<PermissionException>(health.HeartRate.Start);
        var isMonitoringAfterError = health.HeartRate.IsMonitoring;
        _backend.HeartRate.StartError = null;
        await health.HeartRate.Start();

        // Assert
        isMonitoringAfterError.ShouldBeFalse();
        health.HeartRate.IsMonitoring.ShouldBeTrue();
    }

    [Fact]
    public async Task LeavingTheScreen_StopsMeasuringUntilTheUserIsBack()
    {
        // Arrange
        using var health = CreateHealth();
        await health.HeartRate.Start();

        // Act
        _lifecycle.ChangeTo(AppState.Inactive);
        var callsWithTheWristDown = _backend.HeartRate.Calls.ToList();
        _lifecycle.ChangeTo(AppState.Background);
        var isMonitoringInBackground = health.HeartRate.IsMonitoring;
        _lifecycle.ChangeTo(AppState.Active);

        // Assert
        callsWithTheWristDown.ShouldBe(["start"]);
        isMonitoringInBackground.ShouldBeTrue();
        _backend.HeartRate.Calls.ShouldBe(["start", "stop", "start"]);
    }

    [Fact]
    public async Task ComingBack_AfterStop_MeasuresNothing()
    {
        // Arrange
        using var health = CreateHealth();
        await health.HeartRate.Start();
        _lifecycle.ChangeTo(AppState.Background);

        // Act
        await health.HeartRate.Stop();
        _lifecycle.ChangeTo(AppState.Active);

        // Assert
        _backend.HeartRate.Calls.ShouldBe(["start", "stop"]);
    }

    [Fact]
    public async Task ComingBack_WhenTheWatchRefuses_ReportsIt()
    {
        // Arrange
        var failures = new List<Exception>();
        using var health = CreateHealth(events: new WatchEvents((_, exception) => failures.Add(exception)));
        await health.HeartRate.Start();
        _lifecycle.ChangeTo(AppState.Background);
        _backend.HeartRate.StartError = new PermissionException("Not allowed any more.");

        // Act
        _lifecycle.ChangeTo(AppState.Active);

        // Assert
        failures.ShouldHaveSingleItem().ShouldBeOfType<PermissionException>();
    }

    [Fact]
    public async Task Dispose_StopsAndUnsubscribes()
    {
        // Arrange
        var health = CreateHealth();
        health.HeartRate.HeartRateReceived += OnHeartRate;
        await health.HeartRate.Start();

        // Act
        health.Dispose();
        _backend.HeartRate.Send(70);
        _lifecycle.ChangeTo(AppState.Background);
        _lifecycle.ChangeTo(AppState.Active);
        health.HeartRate.HeartRateReceived -= OnHeartRate;

        // Assert
        _lifecycle.HasSubscribers.ShouldBeFalse();
        _backend.HeartRate.Calls.ShouldBe(["start", "stop"]);
        _received.ShouldBeEmpty();
    }

    [Fact]
    public async Task DisposedPage_GetsNoMoreReadings()
    {
        // Arrange
        var state = new HeartRatePageState();
        var host = new RecordingHost();
        var builder = WatchiousApp.CreateBuilder();
        builder.Services.AddSingleton(state);
        var health = CreateHealth();
        builder.Services.AddSingleton<IHealthService>(health);
        await using var app = builder
            .UseWatchiousApp<NavigationRootPage>()
            .AddRoute<NavigationRootPage>("/")
            .AddRoute<HeartRatePage>("/heart-rate")
            .Build();
        await app.StartAsync(host);
        var navigation = app.Services.GetRequiredService<INavigation>();
        await navigation.GoToAsync("/heart-rate");
        _backend.HeartRate.Send(64);

        // Act
        await navigation.GoBackAsync();
        await health.HeartRate.Start();
        _backend.HeartRate.Send(65);

        // Assert
        host.Errors.ShouldBeEmpty();
        state.Received.ShouldBe([64]);
        _backend.HeartRate.Calls.ShouldBe(["start", "stop", "start"]);
    }

    [Fact]
    public async Task BackgroundReadings_GoToEachHandler()
    {
        // Arrange
        var log = new HeartRateLog();
        using var health = CreateHealth(log);
        var first = new DateTimeOffset(2026, 12, 24, 3, 0, 0, TimeSpan.Zero);

        // Act
        await _backend.HeartRate.SendInBackgroundAsync(
            new HeartRateSample(52, first, false),
            new HeartRateSample(54, first.AddMinutes(10), false));

        // Assert
        _backend.HeartRate.Calls.ShouldBe(["background"]);
        var batch = log.Batches.ShouldHaveSingleItem();
        batch.Select(heartRate => heartRate.BeatsPerMinute).ShouldBe([52, 54]);
        batch[1].Timestamp.ShouldBe(first.AddMinutes(10));
    }

    [Fact]
    public void WithoutAHandler_NothingRunsInTheBackground()
    {
        // Act
        using var health = CreateHealth();

        // Assert
        _backend.HeartRate.Calls.ShouldBeEmpty();
    }

    // The user may allow it only after the app's start.
    [Fact]
    public async Task RequestPermissions_StartsTheBackgroundReadingsAgain()
    {
        // Arrange
        using var health = CreateHealth(new HeartRateLog());

        // Act
        await health.RequestPermissions(
            [new HealthPermissionDto { HealthDataType = HealthDataType.HeartRate, PermissionType = PermissionType.Read }],
            canRequestBackgroundReadPermission: true,
            TestContext.Current.CancellationToken);

        // Assert
        _backend.HeartRate.Calls.ShouldBe(["background", "background"]);
    }

    [Fact]
    public async Task WorkoutThatIsNotSaved_IsDiscardedAfterARestartToo()
    {
        // Arrange
        var store = new MemoryWorkoutStore();
        var first = HealthTests.CreateHealth(_backend, store);
        await first.Activity.Start(ActivityType.MindAndBody, options: new WorkoutOptions { SaveInHealth = false });
        first.Dispose();
        var nextBackend = new FakeHealthBackend { IsStillRunning = true };

        // Act
        using var next = HealthTests.CreateHealth(nextBackend, store);
        var active = await next.Activity.GetActive();

        // Assert
        _backend.StartOptions!.SaveInHealth.ShouldBeFalse();
        active.ShouldNotBeNull();
        nextBackend.Calls.ShouldBe(["recover to discard"]);
    }

    private HealthService CreateHealth(HeartRateLog? log = null, WatchEvents? events = null)
    {
        var services = new ServiceCollection();
        if (log is not null)
        {
            services.AddSingleton(log);
            services.AddHeartRateHandler<LoggingHandler>();
        }

        return HealthTests.CreateHealth(_backend, events: events, lifecycle: _lifecycle, services: services.BuildServiceProvider());
    }

    private void OnHeartRate(object? sender, HeartRateReading reading)
    {
        _received.Add(reading);
    }

    private sealed class HeartRateLog
    {
        public List<IReadOnlyList<HeartRateDto>> Batches { get; } = [];
    }

    private sealed class LoggingHandler(HeartRateLog log) : IHeartRateHandler
    {
        public Task OnHeartRatesReceivedAsync(IReadOnlyList<HeartRateDto> heartRates, CancellationToken cancellationToken)
        {
            log.Batches.Add(heartRates);
            return Task.CompletedTask;
        }
    }
}
