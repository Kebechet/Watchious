using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Essentials;
using Watchious.Hosting;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

public class AmbientTests
{
    [Fact]
    public async Task IsAmbient_Cascades_AndFollowsTheScreen()
    {
        // Arrange
        var ambientMode = new FakeAmbientMode { IsAmbient = true };
        await using var app = CreateApp<AmbientPage>(ambientMode);
        var host = new RecordingHost();
        await app.StartAsync(host);
        var before = host.LastTree.Single("Label").Content;

        // Act
        ambientMode.Change(isAmbient: false);

        // Assert
        before.ShouldBe("Dimmed");
        host.LastTree.Single("Label").Content.ShouldBe("Lit");
        host.Errors.ShouldBeEmpty();
    }

    // Wear OS 5 and older treat an app that uses the service differently.
    [Fact]
    public async Task IsAmbient_WhenNoComponentHasIt_LeavesTheServiceAlone()
    {
        // Arrange
        var ambientMode = new FakeAmbientMode();

        // Act
        await using var app = CreateApp<LitPage>(ambientMode);
        await app.StartAsync(new RecordingHost());

        // Assert
        ambientMode.Uses.ShouldBe(0);
    }

    [Fact]
    public async Task IsAmbient_WhenTheAppIsDisposed_IsNoLongerFollowed()
    {
        // Arrange
        var ambientMode = new FakeAmbientMode();
        var app = CreateApp<AmbientPage>(ambientMode);
        await app.StartAsync(new RecordingHost());
        var handlersWhileRunning = ambientMode.Handlers;

        // Act
        await app.DisposeAsync();

        // Assert
        handlersWhileRunning.ShouldBe(1);
        ambientMode.Handlers.ShouldBe(0);
    }

    [Fact]
    public async Task IsAmbient_WithoutTheService_IsFalse()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp<AmbientPage>(ambientMode: null);

        // Act
        await app.StartAsync(host);

        // Assert
        host.LastTree.Single("Label").Content.ShouldBe("Lit");
    }

    [Fact]
    public void Preview_WhenThePageDimsTheScreen_ReportsItAndTicksEveryMinute()
    {
        // Arrange
        var clock = new ManualClock();
        var watch = new PreviewWatch(PreviewPlatform.watchOS);
        using var provider = CreatePreview(watch, clock);
        var ambientMode = provider.GetRequiredService<IAmbientMode>();
        var changes = new List<bool>();
        var ticks = 0;
        ambientMode.AmbientModeChanged += (_, args) => changes.Add(args.IsAmbient);
        ambientMode.AmbientTick += (_, _) => ticks++;
        clock.Advance(TimeSpan.FromMinutes(1));
        var ticksWhileLit = ticks;

        // Act
        watch.Settings = watch.Settings with { IsAmbient = true };
        clock.Advance(TimeSpan.FromSeconds(59));
        var ticksBeforeAMinute = ticks;
        clock.Advance(TimeSpan.FromSeconds(1));
        clock.Advance(TimeSpan.FromMinutes(1));
        watch.Settings = watch.Settings with { IsAmbient = false };
        clock.Advance(TimeSpan.FromMinutes(1));

        // Assert
        changes.ShouldBe([true, false]);
        ticksWhileLit.ShouldBe(0);
        ticksBeforeAMinute.ShouldBe(0);
        ticks.ShouldBe(2);
    }

    [Fact]
    public void Preview_WhenDisposed_NoLongerFollowsThePage()
    {
        // Arrange
        var clock = new ManualClock();
        var watch = new PreviewWatch(PreviewPlatform.WearOS) { Settings = new() { IsAmbient = true } };
        var provider = CreatePreview(watch, clock);
        var ambientMode = provider.GetRequiredService<IAmbientMode>();
        var raised = 0;
        ambientMode.AmbientModeChanged += (_, _) => raised++;
        ambientMode.AmbientTick += (_, _) => raised++;

        // Act
        provider.Dispose();
        clock.Advance(TimeSpan.FromMinutes(1));
        watch.Settings = PreviewSettings.Default;

        // Assert
        raised.ShouldBe(0);
    }

    [Fact]
    public async Task Label_SendsItsAmbientText_BesideItsContent()
    {
        // Act
        var label = await SingleControl.RenderAsync(typeof(Label), new Dictionary<string, object?>
        {
            [nameof(Label.AmbientText)] = "--",
            [nameof(Label.IsPrivate)] = true,
            [nameof(Label.ChildContent)] = (RenderFragment)(content => content.AddContent(0, "142")),
        });

        // Assert
        label.Attribute("AmbientText").ShouldBe("--");
        label.Attribute("IsPrivate").ShouldBe("true");
        label.Content.ShouldBe("142");
    }

    private static WatchiousApp CreateApp<TPage>(FakeAmbientMode? ambientMode)
        where TPage : IComponent
    {
        var builder = WatchiousApp.CreateBuilder();
        if (ambientMode is not null)
        {
            builder.Services.AddSingleton<IAmbientMode>(ambientMode);
        }

        return builder.UseWatchiousApp<TPage>().Build();
    }

    private static ServiceProvider CreatePreview(PreviewWatch watch, ManualClock clock)
    {
        var services = new ServiceCollection();
        PreviewEssentials.AddTo(services, watch);
        services.AddSingleton(TestWatchEvents.Unguarded);
        services.AddSingleton<TimeProvider>(clock);
        return services.BuildServiceProvider();
    }

    private sealed class LitPage : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Label>(0);
            builder.CloseComponent();
        }
    }

    private sealed class FakeAmbientMode : IAmbientMode
    {
        private EventHandler<AmbientModeChangedEventArgs>? _ambientModeChanged;
        private bool _isAmbient;

        public event EventHandler<AmbientModeChangedEventArgs>? AmbientModeChanged
        {
            add
            {
                Uses++;
                _ambientModeChanged += value;
            }
            remove => _ambientModeChanged -= value;
        }

        public event EventHandler? AmbientTick
        {
            add => Uses++;
            remove { }
        }

        public int Uses { get; private set; }

        public int Handlers => _ambientModeChanged?.GetInvocationList().Length ?? 0;

        public bool IsSupported => true;

        public bool IsAmbient
        {
            get
            {
                Uses++;
                return _isAmbient;
            }
            init => _isAmbient = value;
        }

        public void Change(bool isAmbient)
        {
            _isAmbient = isAmbient;
            _ambientModeChanged?.Invoke(this, new AmbientModeChangedEventArgs(isAmbient));
        }
    }
}
