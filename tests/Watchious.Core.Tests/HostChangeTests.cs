using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Essentials;
using Watchious.Hosting;
using Watchious.Navigation;
using Xunit;

namespace Watchious.Core.Tests;

// The app outlives a host, as on Wear OS, where the process has the app and an activity shows it.
public class HostChangeTests
{
    [Fact]
    public async Task Detach_ThePagesOfTheHostNoLongerGetEvents()
    {
        // Arrange
        var sensor = new FakeAccelerometer();
        var host = new RecordingHost();
        await using var app = CreateApp<ReadingPage>(services => services.AddSingleton<IAccelerometer>(sensor));
        await app.StartAsync(host);
        sensor.Raise();
        var batchCount = host.Batches.Count;

        // Act
        await app.DetachAsync(host);
        sensor.Raise();

        // Assert
        sensor.HasSubscribers.ShouldBeFalse();
        batchCount.ShouldBe(2);
        host.Batches.Count.ShouldBe(batchCount);
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task NewHost_AfterTheOldOneIsGone_HasTheSameServicesAndPages()
    {
        // Arrange
        var state = new PageState { Items = ["a", "b"] };
        var firstHost = new RecordingHost();
        var secondHost = new RecordingHost();
        await using var app = CreateApp<NavigationRootPage>(services => services.AddSingleton(state), builder => builder.AddRoute<StaticPage>("/static"));
        await app.StartAsync(firstHost);
        var navigation = app.Services.GetRequiredService<INavigation>();
        await navigation.GoToAsync("/static");
        await app.DetachAsync(firstHost);

        // Act
        await app.StartAsync(secondHost);

        // Assert
        app.Services.GetRequiredService<PageState>().ShouldBeSameAs(state);
        secondHost.LastTree.Descendants().Count(node => node.Type == "Page").ShouldBe(2);
        await navigation.GoBackAsync();
        secondHost.LastTree.Descendants().Count(node => node.Type == "Page").ShouldBe(1);
        firstHost.LastTree.Descendants().Count(node => node.Type == "Page").ShouldBe(2);
        secondHost.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task HostThatAlreadyHasATree_StartsFromNothingAgain()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp<StaticPage>();
        await app.StartAsync(host);
        var tree = host.LastTree.Describe();
        await app.DetachAsync(host);

        // Act
        await app.StartAsync(host);

        // Assert
        host.LastTree.Describe().ShouldBe(tree);
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task SecondHost_TakesTheAppOverAndTheFirstOneGoingAwayDoesNotMatter()
    {
        // Arrange
        var firstHost = new RecordingHost();
        var secondHost = new RecordingHost();
        var state = new PageState { Items = ["a"] };
        await using var app = CreateApp<ClosureListPage>(services => services.AddSingleton(state));
        await app.StartAsync(firstHost);

        // Act
        await app.StartAsync(secondHost);
        await app.DetachAsync(firstHost);
        await app.DispatchEventAsync(secondHost.Button("a").Events["click"], "click", null);

        // Assert
        state.Text.ShouldBe("a");
        firstHost.Batches.Count.ShouldBe(1);
        secondHost.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task Detach_WhileAPageIsStillLoading_DoesNotWaitForIt()
    {
        // Arrange
        var loading = new TaskCompletionSource();
        var host = new RecordingHost();
        await using var app = CreateApp<LoadingPage>(services => services.AddSingleton(loading));
        var start = app.StartAsync(host);

        // Act
        await app.DetachAsync(host).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // Assert
        loading.SetResult();
        await start.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task HostedServices_StartOnceBeforeAnyHostAndRunOnWithoutOne()
    {
        // Arrange
        var service = new CountingHostedService();
        var host = new RecordingHost();
        var app = CreateApp<StaticPage>(services => services.AddHostedService(_ => service));

        // Act
        await app.StartServicesAsync();
        var startsWithoutHost = service.StartCount;
        await app.StartAsync(host);
        await app.DetachAsync(host);
        await app.StartAsync(host);

        // Assert
        startsWithoutHost.ShouldBe(1);
        service.StartCount.ShouldBe(1);
        service.StopCount.ShouldBe(0);
        await app.DisposeAsync();
        service.StopCount.ShouldBe(1);
    }

    [Fact]
    public async Task Navigation_WithoutAHost_ShowsOnTheNextOne()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp<StaticPage>(configure: builder => builder.AddRoute<StaticPage>("/other"));
        var navigation = app.Services.GetRequiredService<INavigation>();

        // Act
        await navigation.GoToAsync("/other");
        await app.StartAsync(host);
        await app.DetachAsync(host);
        await navigation.GoToAsync("/other");
        await app.StartAsync(host);

        // Assert
        host.LastTree.Descendants().Count(node => node.Type == "Page").ShouldBe(3);
        host.Errors.ShouldBeEmpty();
    }

    private static WatchiousApp CreateApp<TPage>(
        Action<IServiceCollection>? configureServices = null,
        Action<WatchiousAppBuilder>? configure = null)
        where TPage : Microsoft.AspNetCore.Components.IComponent
    {
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<TPage>();
        configureServices?.Invoke(builder.Services);
        configure?.Invoke(builder);
        return builder.Build();
    }

    private sealed class FakeAccelerometer : IAccelerometer
    {
        public event EventHandler<AccelerometerChangedEventArgs>? ReadingChanged;

        public bool HasSubscribers => ReadingChanged is not null;

        public bool IsSupported => true;

        public bool IsMonitoring => false;

        public void Start(SensorSpeed sensorSpeed)
        {
        }

        public void Stop()
        {
        }

        public void Raise()
        {
            TestWatchEvents.Unguarded.Raise(ReadingChanged, this, new AccelerometerChangedEventArgs(default));
        }
    }

    private sealed class CountingHostedService : IHostedService
    {
        public int StartCount { get; private set; }

        public int StopCount { get; private set; }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            StartCount++;
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            StopCount++;
            return Task.CompletedTask;
        }
    }
}
