using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.ActivityRecognition;
using Watchious.Essentials;
using Watchious.Navigation;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class ActivityRecognitionTests : IDisposable
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);

    private readonly ManualClock _clock = new();
    private readonly PreviewWatch _watch = new(PreviewPlatform.WearOS);
    private readonly FakeActivityBackend _backend = new();
    private readonly List<RecognizedActivity> _activities = [];
    private readonly List<ServiceProvider> _providers = [];

    public void Dispose()
    {
        _providers.ForEach(provider => provider.Dispose());
    }

    [Theory]
    // In a vehicle, on a bicycle, still, walking, running, unknown, and a number that Google adds later.
    [InlineData("0:90", UserActivity.InVehicle, ActivityConfidence.High)]
    [InlineData("1:75", UserActivity.Cycling, ActivityConfidence.High)]
    [InlineData("3:74", UserActivity.Still, ActivityConfidence.Medium)]
    [InlineData("7:50", UserActivity.Walking, ActivityConfidence.Medium)]
    [InlineData("8:49", UserActivity.Running, ActivityConfidence.Low)]
    [InlineData("4:40", UserActivity.Unknown, ActivityConfidence.Low)]
    [InlineData("99:100", UserActivity.Unknown, ActivityConfidence.High)]
    // On foot, with and without what kind.
    [InlineData("2:92,7:90,8:2,3:5", UserActivity.Walking, ActivityConfidence.High)]
    [InlineData("2:92,8:85,7:7", UserActivity.Running, ActivityConfidence.High)]
    [InlineData("2:60,3:40", UserActivity.Walking, ActivityConfidence.Medium)]
    public void GooglesActivities_BecomeOne(string activities, UserActivity expected, ActivityConfidence confidence)
    {
        // Act
        var activity = PlatformActivities.FromGoogle(Read(activities), Noon);

        // Assert
        activity.ShouldBe(new RecognizedActivity(expected, confidence, Noon));
    }

    [Theory]
    [InlineData("")]
    [InlineData("5:100,3:20")]
    public void TurnOfTheWrist_IsNoActivity(string activities)
    {
        // Act & Assert
        PlatformActivities.FromGoogle(Read(activities), Noon).ShouldBeNull();
    }

    [Theory]
    [InlineData(0, UserActivity.Unknown)]
    [InlineData(1, UserActivity.Still)]
    [InlineData(2, UserActivity.Walking)]
    [InlineData(4, UserActivity.Running)]
    [InlineData(8, UserActivity.InVehicle)]
    [InlineData(16, UserActivity.Cycling)]
    // At a red light, in a car and on a bicycle.
    [InlineData(9, UserActivity.InVehicle)]
    [InlineData(17, UserActivity.Cycling)]
    public void ApplesActivities_BecomeOne(int bits, UserActivity expected)
    {
        // Act
        var activity = PlatformActivities.FromApple(bits, confidence: 1, Noon.ToUnixTimeSeconds() + 0.5);

        // Assert
        activity.ShouldBe(new RecognizedActivity(expected, ActivityConfidence.Medium, Noon.AddSeconds(0.5)));
    }

    [Fact]
    public async Task Activity_ComesOnlyWhenItChanges()
    {
        // Arrange
        using var recognition = CreateService();

        // Act
        await recognition.StartAsync();
        _backend.Report(UserActivity.Walking, ActivityConfidence.Low, Noon);
        _backend.Report(UserActivity.Walking, ActivityConfidence.Low, Noon.AddSeconds(5));
        _backend.Report(UserActivity.Walking, ActivityConfidence.High, Noon.AddSeconds(10));
        _backend.Report(UserActivity.Running, ActivityConfidence.High, Noon.AddSeconds(15));

        // Assert
        _activities.ShouldBe([
            new RecognizedActivity(UserActivity.Walking, ActivityConfidence.Low, Noon),
            new RecognizedActivity(UserActivity.Walking, ActivityConfidence.High, Noon),
            new RecognizedActivity(UserActivity.Running, ActivityConfidence.High, Noon.AddSeconds(15)),
        ]);
    }

    [Fact]
    public async Task NextStart_TellsTheActivityAgain()
    {
        // Arrange
        using var recognition = CreateService();
        await recognition.StartAsync();
        _backend.Report(UserActivity.Still, ActivityConfidence.High, Noon);

        // Act
        recognition.Stop();
        _backend.Report(UserActivity.Walking, ActivityConfidence.High, Noon.AddSeconds(5));
        await recognition.StartAsync();
        _backend.Report(UserActivity.Still, ActivityConfidence.High, Noon.AddSeconds(10));

        // Assert
        _activities.Select(activity => activity.Since).ShouldBe([Noon, Noon.AddSeconds(10)]);
    }

    [Fact]
    public async Task Start_WhileItIsOn_Throws()
    {
        // Arrange
        using var recognition = CreateService();
        await recognition.StartAsync();

        // Act
        await Should.ThrowAsync<InvalidOperationException>(recognition.StartAsync);

        // Assert
        recognition.IsMonitoring.ShouldBeTrue();
        _backend.Calls.ShouldBe(["start"]);
    }

    [Fact]
    public async Task StartThatFails_LeavesItOff()
    {
        // Arrange
        using var recognition = CreateService();
        _backend.StartError = new InvalidOperationException("No Google Play services");

        // Act
        await Should.ThrowAsync<InvalidOperationException>(recognition.StartAsync);

        // Assert
        recognition.IsMonitoring.ShouldBeFalse();
        _backend.Calls.ShouldBe(["start", "stop"]);
    }

    [Fact]
    public async Task Dispose_StopsIt()
    {
        // Arrange
        var recognition = CreateService();
        await recognition.StartAsync();

        // Act
        recognition.Dispose();
        recognition.Dispose();
        _backend.Report(UserActivity.Walking, ActivityConfidence.High, Noon);

        // Assert
        recognition.IsMonitoring.ShouldBeFalse();
        _backend.Calls.ShouldBe(["start", "stop"]);
        _activities.ShouldBeEmpty();
    }

    [Fact]
    public async Task WatchWithoutIt_Throws()
    {
        // Arrange
        using var recognition = CreateService();
        _backend.IsSupported = false;

        // Act & Assert
        await Should.ThrowAsync<FeatureNotSupportedException>(recognition.StartAsync);
        _backend.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task UserWhoRefuses_StopsTheStart()
    {
        // Arrange
        _watch.Settings = _watch.Settings with { PermissionAnswer = PermissionStatus.Denied };
        using var recognition = CreateService();

        // Act & Assert
        await Should.ThrowAsync<PermissionException>(recognition.StartAsync);
        recognition.IsMonitoring.ShouldBeFalse();
        _backend.Calls.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(0, UserActivity.Still)]
    [InlineData(5, UserActivity.Walking)]
    [InlineData(7, UserActivity.Running)]
    [InlineData(20, UserActivity.Cycling)]
    [InlineData(35, UserActivity.InVehicle)]
    public async Task PreviewsUser_DoesWhatTheSpeedSays(int speed, UserActivity expected)
    {
        // Arrange
        _watch.Settings = _watch.Settings with { Speed = speed };
        var recognition = CreatePreview().GetRequiredService<IActivityRecognition>();
        recognition.ActivityChanged += OnActivity;

        // Act
        await recognition.StartAsync();

        // Assert
        recognition.IsSupported.ShouldBeTrue();
        _activities.ShouldBe([new RecognizedActivity(expected, ActivityConfidence.High, _clock.GetUtcNow())]);
    }

    [Fact]
    public async Task PreviewsUser_WhoGetsOnABike_IsNoticed()
    {
        // Arrange
        _watch.Settings = _watch.Settings with { Speed = 5 };
        var recognition = CreatePreview().GetRequiredService<IActivityRecognition>();
        recognition.ActivityChanged += OnActivity;
        await recognition.StartAsync();
        _clock.Advance(TimeSpan.FromSeconds(3));

        // Act
        _watch.Settings = _watch.Settings with { Speed = 25 };
        _clock.Advance(TimeSpan.FromSeconds(1));
        recognition.Stop();
        _watch.Settings = _watch.Settings with { Speed = 0 };
        _clock.Advance(TimeSpan.FromSeconds(5));

        // Assert
        _activities.Select(activity => activity.Activity).ShouldBe([UserActivity.Walking, UserActivity.Cycling]);
    }

    [Fact]
    public async Task PreviewsUser_IsNoLongerWatchedAfterStop()
    {
        // Arrange
        var activities = new SimulatedActivities(CreatePreview().GetRequiredService<ISimulatedWatch>());
        await activities.StartAsync(_activities.Add);
        _clock.Advance(TimeSpan.FromSeconds(1));

        // Act
        activities.Stop();
        _clock.Advance(TimeSpan.FromSeconds(5));

        // Assert
        _activities.Count.ShouldBe(2);
    }

    private static List<(int Type, int Percent)> Read(string activities)
    {
        return [.. activities.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(activity => activity.Split(':'))
            .Select(parts => (int.Parse(parts[0]), int.Parse(parts[1])))];
    }

    private void OnActivity(object? sender, RecognizedActivity activity)
    {
        _activities.Add(activity);
    }

    private ActivityRecognitionService CreateService()
    {
        var recognition = new ActivityRecognitionService(_backend, CreatePreview().GetRequiredService<IPermissions>(), TestWatchEvents.Unguarded);
        recognition.ActivityChanged += OnActivity;
        return recognition;
    }

    private ServiceProvider CreatePreview()
    {
        var services = new ServiceCollection();
        services.AddSingleton(TestWatchEvents.Unguarded);
        services.AddSingleton<TimeProvider>(_clock);
        services.AddActivityRecognition();
        services.AddSingleton(new DialogService(new WatchiousTexts()));
        PreviewEssentials.AddTo(services, _watch);
        services.AddLogging(logging => logging.ClearProviders());
        var provider = services.BuildServiceProvider();
        _providers.Add(provider);
        return provider;
    }

    private sealed class FakeActivityBackend : IActivityBackend
    {
        private Action<RecognizedActivity>? _received;

        public List<string> Calls { get; } = [];

        public Exception? StartError { get; set; }

        public bool IsSupported { get; set; } = true;

        public Task StartAsync(Action<RecognizedActivity> received)
        {
            Calls.Add("start");
            _received = received;
            return StartError is null ? Task.CompletedTask : Task.FromException(StartError);
        }

        public void Stop()
        {
            Calls.Add("stop");
        }

        // Also after Stop, as a watch that is late.
        public void Report(UserActivity activity, ActivityConfidence confidence, DateTimeOffset time)
        {
            _received?.Invoke(new RecognizedActivity(activity, confidence, time));
        }
    }
}
