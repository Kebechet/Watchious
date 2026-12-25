using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Hosting;
using Watchious.Preview;
using Watchious.Samples.Counter;
using Xunit;

namespace Watchious.Core.Tests;

public class AnimationTests
{
    public static TheoryData<Animation, string> Animations => new()
    {
        { Animation.Default, "Spring 0.5 0" },
        { Animation.Linear(), "Linear 0.35" },
        { Animation.EaseIn(1), "EaseIn 1" },
        { Animation.EaseOut(0.25), "EaseOut 0.25" },
        { Animation.EaseInOut(4), "EaseInOut 4" },
        { Animation.Spring(0.6, 0.3), "Spring 0.6 0.3" },
    };

    [Theory]
    [MemberData(nameof(Animations))]
    public async Task Control_SendsItsAnimation(Animation animation, string expected)
    {
        // Act
        var progress = await SingleControl.RenderAsync(typeof(ProgressView), new Dictionary<string, object?>
        {
            [nameof(ProgressView.Value)] = 0.5,
            [nameof(ProgressView.Animation)] = animation,
        });

        // Assert
        progress.Attribute("Animation").ShouldBe(expected);
    }

    [Fact]
    public void Animation_WhereNumbersHaveACommaInThem_IsWrittenWithAPoint()
    {
        // Arrange
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("sk-SK");

            // Act
            var animation = Animation.Spring(1.5, 0.25);

            // Assert
            animation.ToProtocol().ShouldBe("Spring 1.5 0.25");
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Animation_ThatTakesNoTimeOrForever_IsRefused(double seconds)
    {
        // Act
        var create = () => Animation.Linear(seconds);

        // Assert
        create.ShouldThrow<ArgumentOutOfRangeException>().ParamName.ShouldBe("seconds");
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1)]
    [InlineData(double.NaN)]
    public void Spring_ThatWouldNeverRest_IsRefused(double bounce)
    {
        // Act
        var create = () => Animation.Spring(0.5, bounce);

        // Assert
        create.ShouldThrow<ArgumentOutOfRangeException>().ParamName.ShouldBe("bounce");
    }

    [Fact]
    public async Task Label_SendsHowItComesAndHowItsTextChanges()
    {
        // Act
        var label = await SingleControl.RenderAsync(typeof(Label), new Dictionary<string, object?>
        {
            [nameof(Label.Transition)] = Transition.Opacity | Transition.Slide,
            [nameof(Label.ContentTransition)] = ContentTransition.NumericText,
        });

        // Assert
        label.Attribute("Transition").ShouldBe("Opacity, Slide");
        label.Attribute("ContentTransition").ShouldBe("NumericText");
    }

    [Fact]
    public async Task Label_WithoutAnyOfThem_SendsNothing()
    {
        // Act
        var label = await SingleControl.RenderAsync(typeof(Label), new Dictionary<string, object?>
        {
            [nameof(Label.Transition)] = Transition.None,
            [nameof(Label.ContentTransition)] = ContentTransition.Identity,
        });

        // Assert
        label.Attributes.Keys.ShouldNotContain(name => name.Contains("Transition") || name.Contains("Animation"));
    }

    [Fact]
    public async Task Page_SendsTheAnimationOfItsBackground_InOneChangeWithIt()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = WatchiousApp.CreateBuilder().UseWatchiousApp<GlowingPage>().Build();
        await app.StartAsync(host);
        var before = host.LastTree.Single("Page").Attributes.GetValueOrDefault("BackgroundAnimation");
        var batches = host.Batches.Count;

        // Act
        await app.DispatchEventAsync(host.Button("Breathe").Events["click"], "click", null);

        // Assert
        before.ShouldBeNull();
        host.Batches.Count.ShouldBe(batches + 1);
        var page = host.LastTree.Single("Page");
        page.Attribute("Background").ShouldBe("#008080FF");
        page.Attribute("BackgroundAnimation").ShouldBe("EaseInOut 4");
    }

    [Theory]
    [InlineData(null, false, false, false, false)]
    [InlineData("", false, false, false, false)]
    [InlineData("ReduceMotion", true, false, false, false)]
    [InlineData("ReduceTransparency,HighContrast,ScreenReader", false, true, true, true)]
    [InlineData("LessMotion", false, false, false, false)]
    public void Preview_HasTheAccessibilitySettingsOfThePagesAddress(string? names, bool isMotionReduced, bool isTransparencyReduced, bool isContrastHigh, bool isScreenReaderOn)
    {
        // Arrange
        var address = names is null ? new Dictionary<string, string>() : new() { ["accessibility"] = names };
        var watch = new PreviewWatch(PreviewPlatform.watchOS) { Settings = PreviewSettings.Default.With(address) };
        using var provider = CreatePreview(watch);

        // Act
        var settings = provider.GetRequiredService<IAccessibilitySettings>();

        // Assert
        settings.IsReduceMotionEnabled.ShouldBe(isMotionReduced);
        settings.IsReduceTransparencyEnabled.ShouldBe(isTransparencyReduced);
        settings.IsHighContrastEnabled.ShouldBe(isContrastHigh);
        settings.IsScreenReaderEnabled.ShouldBe(isScreenReaderOn);
    }

    [Fact]
    public void Preview_WhenAnAccessibilitySettingChanges_SaysSoOnce_AndNotAfterItsEnd()
    {
        // Arrange
        var watch = new PreviewWatch(PreviewPlatform.WearOS);
        var provider = CreatePreview(watch);
        var settings = provider.GetRequiredService<IAccessibilitySettings>();
        var seen = new List<bool>();
        settings.SettingsChanged += (_, _) => seen.Add(settings.IsReduceMotionEnabled);

        // Act
        watch.Settings = new() { Accessibility = PreviewAccessibility.ReduceMotion };
        watch.Settings = new() { Accessibility = PreviewAccessibility.ReduceMotion };
        watch.Settings = new();
        provider.Dispose();
        watch.Settings = new() { Accessibility = PreviewAccessibility.ReduceMotion };

        // Assert
        seen.ShouldBe([true, false]);
    }

    [Fact]
    public async Task AnimationsPage_FollowsTheSettings_UntilItIsGone()
    {
        // Arrange
        var settings = new FakeAccessibilitySettings();
        var builder = WatchiousApp.CreateBuilder();
        builder.Services.AddSingleton<IAccessibilitySettings>(settings);
        var app = builder.UseWatchiousApp<AnimationsPage>().Build();
        var host = new RecordingHost();
        await app.StartAsync(host);
        var texts = () => host.LastTree.Descendants().Where(node => node.Type == "Label").Select(node => node.Content);
        var handlers = settings.Handlers;
        texts().ShouldContain("Reduce Motion is off");

        // Act
        settings.ReduceMotion();
        await app.DisposeAsync();

        // Assert
        host.Errors.ShouldBeEmpty();
        texts().ShouldContain("Reduce Motion is on");
        handlers.ShouldBe(1);
        settings.Handlers.ShouldBe(0);
    }

    private static ServiceProvider CreatePreview(PreviewWatch watch)
    {
        var services = new ServiceCollection();
        PreviewEssentials.AddTo(services, watch);
        services.AddSingleton(TestWatchEvents.Unguarded);
        return services.BuildServiceProvider();
    }

    private sealed class GlowingPage : PageBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Button>(0);
            builder.AddComponentParameter(1, nameof(Button.Text), "Breathe");
            builder.AddComponentParameter(2, nameof(Button.OnClick), EventCallback.Factory.Create(this, Breathe));
            builder.CloseComponent();
        }

        private void Breathe()
        {
            BackgroundAnimation = Animation.EaseInOut(4);
            BackgroundColor = Colors.Teal;
        }
    }

    private sealed class FakeAccessibilitySettings : IAccessibilitySettings
    {
        public event EventHandler? SettingsChanged;

        public int Handlers => SettingsChanged?.GetInvocationList().Length ?? 0;

        public bool IsReduceMotionEnabled { get; private set; }

        public bool IsReduceTransparencyEnabled => false;

        public bool IsHighContrastEnabled => false;

        public bool IsScreenReaderEnabled => false;

        public void ReduceMotion()
        {
            IsReduceMotionEnabled = true;
            SettingsChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
