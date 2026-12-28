using System.Globalization;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Essentials;
using Watchious.Glance;
using Watchious.Hosting;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class ControlToggleTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private readonly List<string> _failures = [];

    // ControlWidgets.swift and simulation.js read it.
    [Theory]
    [InlineData(true, """{"stamp":"1.0 (1) ","isOn":true}""")]
    [InlineData(false, """{"stamp":"1.0 (1) ","isOn":false}""")]
    public void WhatTheWatchReads_IsTheState(bool isOn, string expected)
    {
        // Act
        var json = new ControlToggleData("1.0 (1) ", isOn).ToJson();

        // Assert
        json.ShouldBe(expected);
    }

    [Fact]
    public async Task Start_TellsTheWatch_AndOnlyOnce()
    {
        // Arrange
        var watch = new FakeGlanceSurface();
        await using var services = CreateServices(new Toggle { IsOn = true });
        using var first = new ControlToggles(services, watch, declaredIds: ["silent"]);
        using var second = new ControlToggles(services, watch, declaredIds: ["silent"]);

        // Act
        await first.StartAsync(TestContext.Current.CancellationToken);
        await GlanceFakes.WaitUntilAsync(() => watch.Updates == 1);
        await second.StartAsync(TestContext.Current.CancellationToken);
        await second.UpdateAsync("silent", TestContext.Current.CancellationToken);

        // Assert
        watch.Shown["silent"].ShouldContain("\"isOn\":true");
        watch.Updates.ShouldBe(2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Tap_IsDoneByTheAppsClass_BeforeTheWatchAsksAgain(bool isOn)
    {
        // Arrange
        var watch = new FakeGlanceSurface();
        var toggle = new Toggle { IsOn = !isOn };
        await using var services = CreateServices(toggle);
        using var toggles = await StartAsync(services, watch);

        // Act
        await watch.Set!("silent", isOn).WaitAsync(Limit, TestContext.Current.CancellationToken);

        // Assert
        toggle.IsOn.ShouldBe(isOn);
        watch.Shown["silent"].ShouldContain($"\"isOn\":{(isOn ? "true" : "false")}");
        _failures.ShouldBeEmpty();
    }

    [Fact]
    public async Task Tap_DoesNotRunOnTheThreadThatDrawsThePages()
    {
        // Arrange
        var watch = new FakeGlanceSurface();
        int? thread = null;
        await using var services = CreateServices(new Toggle
        {
            OnSet = () =>
            {
                thread = Environment.CurrentManagedThreadId;
                return Task.CompletedTask;
            },
        });
        using var toggles = await StartAsync(services, watch);
        var tap = Task.CompletedTask;

        // Act
        var pages = new Thread(() => tap = watch.Set!("silent", true));
        pages.Start();
        pages.Join(Limit).ShouldBeTrue();
        await tap.WaitAsync(Limit, TestContext.Current.CancellationToken);

        // Assert
        thread.ShouldNotBeNull();
        thread.ShouldNotBe(pages.ManagedThreadId);
    }

    [Fact]
    public async Task Tap_HasItsOwnScope_WhichEndsWithIt()
    {
        // Arrange
        var log = new List<string>();
        var watch = new FakeGlanceSurface();
        await using var services = CreateServices(new Toggle(), createToggle: provider =>
        {
            provider.GetRequiredService<Session>();
            return new Toggle();
        }, log: log);
        using var toggles = await StartAsync(services, watch);
        await GlanceFakes.WaitUntilAsync(() => log.Count == 2);
        log.Clear();

        // Act
        await watch.Set!("silent", true).WaitAsync(Limit, TestContext.Current.CancellationToken);

        // Assert
        log.ShouldBe(["made", "disposed", "made", "disposed"]);
    }

    [Fact]
    public async Task TapThatFails_IsReported_AndTheWatchLearnsTheTruth()
    {
        // Arrange
        var watch = new FakeGlanceSurface();
        await using var services = CreateServices(new Toggle { OnSet = () => throw new InvalidOperationException("No.") });
        using var toggles = await StartAsync(services, watch);
        watch.Shown.Clear();

        // Act
        await watch.Set!("silent", true).WaitAsync(Limit, TestContext.Current.CancellationToken);

        // Assert
        _failures.ShouldBe(["IControlToggle of silent: No."]);
        watch.Shown["silent"].ShouldContain("\"isOn\":false");
    }

    [Fact]
    public async Task TapOnAToggleThatTheAppNoLongerHas_IsReported()
    {
        // Arrange
        var watch = new FakeGlanceSurface();
        await using var services = CreateServices(new Toggle());
        using var toggles = await StartAsync(services, watch);

        // Act
        await watch.Set!("gone", true).WaitAsync(Limit, TestContext.Current.CancellationToken);

        // Assert
        _failures.ShouldHaveSingleItem().ShouldStartWith("IControlToggle of gone: The app has no toggle \"gone\". Call builder.AddControlToggle<...>(\"gone\").");
    }

    [Fact]
    public async Task QuickTaps_AreDoneInTheirOrder()
    {
        // Arrange
        var watch = new FakeGlanceSurface();
        var release = new TaskCompletionSource();
        var toggle = new Toggle { OnSet = () => release.Task };
        await using var services = CreateServices(toggle);
        using var toggles = await StartAsync(services, watch);

        // Act
        var first = watch.Set!("silent", true);
        var second = watch.Set!("silent", false);
        await GlanceFakes.WaitUntilAsync(() => toggle.Taps.Count > 0);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        var tapsBefore = toggle.Taps.Count;
        release.SetResult();
        await Task.WhenAll(first, second).WaitAsync(Limit, TestContext.Current.CancellationToken);

        // Assert
        tapsBefore.ShouldBe(1);
        toggle.Taps.ShouldBe([true, false]);
        watch.Shown["silent"].ShouldContain("\"isOn\":false");
    }

    [Fact]
    public async Task Start_WithoutAClassForAToggleOfTheProject_SaysWhatIsMissing()
    {
        // Arrange
        await using var services = CreateServices(new Toggle());
        using var toggles = new ControlToggles(services, new FakeGlanceSurface(), declaredIds: ["silent", "light"]);

        // Act
        var start = () => toggles.StartAsync(TestContext.Current.CancellationToken);

        // Assert
        (await start.ShouldThrowAsync<InvalidOperationException>()).Message.ShouldContain("the toggle \"light\"");
    }

    [Fact]
    public void AddControlToggle_WithTheIdOfACard_IsAToggleOfItsOwn_WhichTheInspectorDoesNotShow()
    {
        // Arrange
        var builder = WatchiousApp.CreateBuilder();
        builder.AddGlanceCard<Card>("silent");

        // Act
        builder.AddControlToggle<Toggle>("silent");

        // Assert
        Should.Throw<ArgumentException>(() => builder.AddControlToggle<Toggle>("silent")).Message.ShouldContain("two toggles with the id \"silent\"");
        builder.Services.Count(service => service.ServiceType == typeof(IControlToggles)).ShouldBe(1);
        builder.Services.Count(service => service.ServiceType == typeof(IInspectedGlance)).ShouldBe(1);
    }

    [Fact]
    public async Task Preview_OfAnAppleWatch_HasThemOnThePage_WhichCanTapThem()
    {
        // Arrange
        var sent = new List<string>();
        var watch = new PreviewWatch(PreviewPlatform.watchOS);
        watch.PageMessage += OnPageMessage;
        var watchFace = new SimulatedWatchFace(watch);
        await using var services = CreateServices(new Toggle(), watchFace, isAppleWatch: true);
        using var toggles = new ControlToggles(services, GlanceSurface.CreateForControls(services), declaredIds: null);
        await toggles.StartAsync(TestContext.Current.CancellationToken);
        await toggles.UpdateAsync("silent", TestContext.Current.CancellationToken);
        await GlanceFakes.WaitUntilAsync(() => Read().Length == 2);

        // Act
        await watchFace.SetToggleAsync("silent", true).WaitAsync(Limit, TestContext.Current.CancellationToken);
        watchFace.ShowAgain();
        watch.PageMessage -= OnPageMessage;

        // Assert
        var expected = $$$"""{"toggle":{"id":"silent","data":"{\u0022stamp\u0022:\u00221.0 (1) {{{CultureInfo.CurrentUICulture.Name}}}\u0022,\u0022isOn\u0022:true}"}}""";
        Read().Skip(2).ShouldBe([expected, expected]);

        string[] Read()
        {
            lock (sent)
            {
                return [.. sent];
            }
        }

        void OnPageMessage(byte[] json)
        {
            lock (sent)
            {
                sent.Add(Encoding.UTF8.GetString(json));
            }
        }
    }

    [Fact]
    public async Task Preview_OfAWearOSWatch_HasNone()
    {
        // Arrange
        var watchFace = new FakeWatchFace();
        await using var services = CreateServices(new Toggle(), watchFace, isAppleWatch: false);
        using var toggles = new ControlToggles(services, GlanceSurface.CreateForControls(services), declaredIds: null);

        // Act
        await toggles.StartAsync(TestContext.Current.CancellationToken);
        await toggles.UpdateAsync("silent", TestContext.Current.CancellationToken);

        // Assert
        watchFace.Toggles.ShouldBeEmpty();
        watchFace.SetToggle.ShouldBeNull();
    }

    [Fact]
    public void PageMessage_WithAToggle_IsRead()
    {
        // Act
        var on = ClientMessage.Parse("""{"toggle":{"id":"silent","isOn":true}}"""u8);
        var off = ClientMessage.Parse("""{"toggle":{"id":"silent","isOn":false}}"""u8);
        var broken = ClientMessage.Parse("""{"toggle":{"id":"silent"}}"""u8);

        // Assert
        on.ShouldNotBeNull();
        on.Value.Kind.ShouldBe(ClientMessageKind.ControlToggle);
        on.Value.Name.ShouldBe("silent");
        on.Value.IsOn.ShouldBeTrue();
        off.ShouldNotBeNull();
        off.Value.IsOn.ShouldBeFalse();
        broken.ShouldBeNull();
    }

    private static async Task<ControlToggles> StartAsync(IServiceProvider services, FakeGlanceSurface watch)
    {
        var toggles = new ControlToggles(services, watch, declaredIds: null);
        await toggles.StartAsync(TestContext.Current.CancellationToken);
        await GlanceFakes.WaitUntilAsync(() => watch.Updates == 1);
        return toggles;
    }

    private ServiceProvider CreateServices(
        Toggle toggle, ISimulatedWatchFace? watchFace = null, bool isAppleWatch = true, Func<IServiceProvider, IControlToggle>? createToggle = null, List<string>? log = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IAppInfo>(new FakeGlanceAppInfo());
        services.AddSingleton(new WatchEvents((name, exception) => _failures.Add($"{name}: {exception.Message}")));
        services.AddSingleton<ISimulatedWatch>(new FakeSimulatedWatch { IsAppleWatch = isAppleWatch });
        services.AddSingleton(new ControlToggleRegistration("silent", createToggle ?? (_ => toggle)));
        services.AddScoped(_ => new Session(log ?? []));
        if (watchFace is not null)
        {
            services.AddSingleton(watchFace);
        }

        return services.BuildServiceProvider(validateScopes: true);
    }

    private sealed class Session : IDisposable
    {
        private readonly List<string> _log;

        public Session(List<string> log)
        {
            _log = log;
            _log.Add("made");
        }

        public void Dispose()
        {
            _log.Add("disposed");
        }
    }

    private sealed class Toggle : IControlToggle
    {
        public bool IsOn { get; set; }

        public Func<Task> OnSet { get; init; } = () => Task.CompletedTask;

        public List<bool> Taps { get; } = [];

        public Task<bool> GetIsOnAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult(IsOn);
        }

        public async Task SetIsOnAsync(bool isOn, CancellationToken cancellationToken)
        {
            Taps.Add(isOn);
            await OnSet();
            IsOn = isOn;
        }
    }

    private sealed class Card : IGlanceCardProvider
    {
        public Task<IReadOnlyList<GlanceCard>> GetCardsAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<GlanceCard>>([]);
        }
    }
}
