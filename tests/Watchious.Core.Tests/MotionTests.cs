using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

// How a control is drawn away from its place, on its way there and again and again (https://github.com/Kebechet/Watchious/issues/128).
public class MotionTests
{
    // Long enough that no test sees its end.
    private const uint Long = 60_000;

    public static TheoryData<RepeatingAnimation, string> RepeatingAnimations => new()
    {
        { RepeatingAnimation.Pulse(), "Pulse 1 1.2" },
        { RepeatingAnimation.Pulse(0.5, 8), "Pulse 8 0.5" },
        { RepeatingAnimation.Fade(), "Fade 1.5 0.3" },
        { RepeatingAnimation.Spin(), "Spin 2" },
        { RepeatingAnimation.Spin(0.75), "Spin 0.75" },
    };

    public static TheoryData<Func<RepeatingAnimation>, string> WrongAnimations => new()
    {
        { () => RepeatingAnimation.Pulse(seconds: 0), "seconds" },
        { () => RepeatingAnimation.Fade(seconds: -1), "seconds" },
        { () => RepeatingAnimation.Spin(double.PositiveInfinity), "seconds" },
        { () => RepeatingAnimation.Pulse(-1), "scale" },
        { () => RepeatingAnimation.Pulse(double.NaN), "scale" },
        { () => RepeatingAnimation.Fade(1.1), "opacity" },
        { () => RepeatingAnimation.Fade(double.NaN), "opacity" },
    };

    [Theory]
    [InlineData(1, 0, 0, 0, null)]
    [InlineData(1.5, 0, 0, 0, "1.5 0 0 0")]
    [InlineData(1, 90, 0, 0, "1 90 0 0")]
    [InlineData(0, -5, 12, -3.25, "0 -5 12 -3.25")]
    [InlineData(double.NaN, double.PositiveInfinity, double.NaN, 4, "1 0 0 4")]
    public async Task Control_SendsHowItIsDrawn(double scale, double rotation, double x, double y, string? expected)
    {
        // Act
        var label = await SingleControl.RenderAsync(typeof(Label), new()
        {
            [nameof(View.Scale)] = scale,
            [nameof(View.Rotation)] = rotation,
            [nameof(View.TranslationX)] = x,
            [nameof(View.TranslationY)] = y,
        });

        // Assert
        label.Attributes.GetValueOrDefault("Transform").ShouldBe(expected);
    }

    [Theory]
    [MemberData(nameof(RepeatingAnimations))]
    public async Task Control_SendsWhatItRepeats(RepeatingAnimation animation, string expected)
    {
        // Act
        var image = await SingleControl.RenderAsync(typeof(Image), new() { [nameof(View.RepeatingAnimation)] = animation });

        // Assert
        image.Attribute("RepeatingAnimation").ShouldBe(expected);
    }

    [Theory]
    [MemberData(nameof(WrongAnimations))]
    public void RepeatingAnimation_ThatCantBeDrawn_IsRefused(Func<RepeatingAnimation> create, string parameter)
    {
        // Act
        var animation = () => create();

        // Assert
        animation.ShouldThrow<ArgumentOutOfRangeException>().ParamName.ShouldBe(parameter);
    }

    [Fact]
    public void RepeatingAnimation_WhereNumbersHaveACommaInThem_IsWrittenWithAPoint()
    {
        // Arrange
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("sk-SK");

            // Act
            var animation = RepeatingAnimation.Pulse(1.5, 0.25);

            // Assert
            animation.ToProtocol().ShouldBe("Pulse 0.25 1.5");
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(0.2, 2)]
    [InlineData(0.5, 2.92)]
    [InlineData(0.9, 14.6)]
    public void Spring_ThatBouncesMore_TakesLongerToRest(double bounce, double seconds)
    {
        // Act
        var duration = Animation.Spring(2, bounce).Duration;

        // Assert
        duration.TotalSeconds.ShouldBe(seconds, 0.001);
        Animation.Linear(1e300).Duration.ShouldBe(TimeSpan.FromDays(1));
    }

    [Fact]
    public async Task ScaleToAsync_SendsTheNewScaleAndHowItGetsThere_AndEndsWithFalse()
    {
        // Arrange
        await using var page = await MotionPage.StartAsync();

        // Act
        var isCanceled = await page.RunAsync(label => label.ScaleToAsync(1.3, 20));

        // Assert
        isCanceled.ShouldBeFalse();
        page.Label.Attribute("Transform").ShouldBe("1.3 0 0 0");
        page.Label.Attribute("Motion").ShouldBe("Scale Linear 0.02");
    }

    [Fact]
    public async Task Motion_ThatHasEnded_StaysWhenThePageRendersAgain_WithoutMovingAnyMore()
    {
        // Arrange
        await using var page = await MotionPage.StartAsync();
        await page.RunAsync(label => label.RotateToAsync(90, 1));

        // Act
        await page.RenderAsync(text: "Other");

        // Assert
        page.Label.Content.ShouldBe("Other");
        page.Label.Attribute("Transform").ShouldBe("1 90 0 0");
        page.Label.Attributes.ShouldNotContainKey("Motion");
    }

    [Fact]
    public async Task Motion_EndsWithTrue_WhenThePageGivesTheParameterAnotherValue()
    {
        // Arrange
        await using var page = await MotionPage.StartAsync();
        var motion = page.RunAsync(label => label.ScaleToAsync(1.3, Long));

        // Act
        await page.RenderAsync(scale: 0.5);

        // Assert
        (await motion).ShouldBeTrue();
        page.Label.Attribute("Transform").ShouldBe("0.5 0 0 0");
        page.Label.Attributes.ShouldNotContainKey("Motion");
    }

    [Fact]
    public async Task Motion_EndsWithTrue_WhenAnotherOneOfItsKindStarts()
    {
        // Arrange
        await using var page = await MotionPage.StartAsync();
        var first = page.RunAsync(label => label.TranslateToAsync(10, 0, Long));

        // Act
        var second = page.RunAsync(label => label.TranslateToAsync(0, 5, Animation.EaseIn(60)));

        // Assert
        (await first).ShouldBeTrue();
        second.IsCompleted.ShouldBeFalse();
        page.Label.Attribute("Transform").ShouldBe("1 0 0 5");
        page.Label.Attribute("Motion").ShouldBe("Translation EaseIn 60");
    }

    [Fact]
    public async Task Motions_OfSeveralKinds_GoOnSideBySide()
    {
        // Arrange
        await using var page = await MotionPage.StartAsync();
        var fade = page.RunAsync(label => label.FadeToAsync(0.2, Animation.Spring(60, 0.25)));

        // Act
        var turn = page.RunAsync(label => label.RotateToAsync(-45, Long));

        // Assert
        fade.IsCompleted.ShouldBeFalse();
        turn.IsCompleted.ShouldBeFalse();
        page.Label.Attribute("Opacity").ShouldBe("0.2");
        page.Label.Attribute("Transform").ShouldBe("1 -45 0 0");
        page.Label.Attribute("Motion").ShouldBe("Opacity Spring 60 0.25, Rotation Linear 60");
    }

    [Fact]
    public async Task Motion_OfAControlThatGoesAway_IsCanceled()
    {
        // Arrange
        await using var page = await MotionPage.StartAsync();
        var motion = page.RunAsync(label => label.FadeToAsync(0, Long));

        // Act
        await page.RenderAsync(isShown: false);
        var late = page.RunAsync(label => label.FadeToAsync(1, Long));

        // Assert
        await motion.ShouldThrowAsync<TaskCanceledException>();
        await late.ShouldThrowAsync<TaskCanceledException>();
    }

    [Fact]
    public async Task Motion_WithoutALength_IsThereAtOnce()
    {
        // Arrange
        await using var page = await MotionPage.StartAsync();

        // Act
        var isCanceled = await page.RunAsync(label => label.ScaleToAsync(2, 0));

        // Assert
        isCanceled.ShouldBeFalse();
        page.Label.Attribute("Transform").ShouldBe("2 0 0 0");
    }

    [Fact]
    public async Task Motion_ToWhatIsNoNumber_IsRefused()
    {
        // Arrange
        await using var page = await MotionPage.StartAsync();

        // Act
        var move = () => page.RunAsync(label => label.TranslateToAsync(0, double.NaN));

        // Assert
        await move.ShouldThrowAsync<ArgumentOutOfRangeException>();
    }

    // One Label, whose page can show it differently or not at all.
    private sealed class MotionPage(WatchiousApp app, RecordingHost host, LabelPage page) : IAsyncDisposable
    {
        public UiNode Label => host.LastTree.Single("Label");

        public static async Task<MotionPage> StartAsync()
        {
            var host = new RecordingHost();
            var created = new CreatedPage();
            var builder = WatchiousApp.CreateBuilder();
            builder.Services.AddSingleton(created);
            var app = builder.UseWatchiousApp<LabelPage>().Build();
            await app.StartAsync(host);
            return new MotionPage(app, host, created.Page!);
        }

        public Task<bool> RunAsync(Func<Label, Task<bool>> move)
        {
            return page.RunAsync(move);
        }

        public Task RenderAsync(string text = "Text", double scale = 1, bool isShown = true)
        {
            return page.RenderAsync(text, scale, isShown);
        }

        public ValueTask DisposeAsync()
        {
            return app.DisposeAsync();
        }
    }

    private sealed class CreatedPage
    {
        public LabelPage? Page { get; set; }
    }

    private sealed class LabelPage : PageBase
    {
        private string _text = "Text";
        private double _scale = 1;
        private bool _isShown = true;
        private Label? _label;

        [Inject]
        public CreatedPage Created { get; set; } = null!;

        // InvokeAsync would end with the motion, and not with its start.
        public async Task<bool> RunAsync(Func<Label, Task<bool>> move)
        {
            Task<bool>? motion = null;
            await InvokeAsync(() => motion = move(_label!));
            return await motion!;
        }

        public Task RenderAsync(string text, double scale, bool isShown)
        {
            (_text, _scale, _isShown) = (text, scale, isShown);
            return InvokeAsync(StateHasChanged);
        }

        protected override void OnInitialized()
        {
            Created.Page = this;
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            if (!_isShown)
            {
                return;
            }

            builder.OpenComponent<Label>(0);
            builder.AddComponentParameter(1, nameof(Label.Scale), _scale);
            builder.AddComponentParameter(2, nameof(Label.ChildContent), (RenderFragment)(content => content.AddContent(0, _text)));
            builder.AddComponentReferenceCapture(3, label => _label = (Label)label);
            builder.CloseComponent();
        }
    }
}
