using Microsoft.AspNetCore.Components;
using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

public class FocusTests
{
    [Theory]
    [InlineData(typeof(Slider))]
    [InlineData(typeof(Stepper))]
    [InlineData(typeof(Picker))]
    [InlineData(typeof(DigitalCrownRotation))]
    public async Task IsFocused_IsSentForEachControlThatTheCrownTurns(Type type)
    {
        // Act
        var focused = await SingleControl.RenderAsync(type, new() { ["IsFocused"] = true });
        var other = await SingleControl.RenderAsync(type, []);

        // Assert
        focused.Attribute("IsFocused").ShouldBe("true");
        other.Attributes.ShouldNotContainKey("IsFocused");
        other.Events.ShouldContainKey("focuschanged");
    }

    [Fact]
    public async Task Focus_ThatTheUserTakesElsewhere_StaysThere()
    {
        // Arrange
        await using var watch = await StartAsync();
        watch.Find<Slider>().IsFocused.ShouldBeTrue();

        // Act
        await watch.Find<Stepper>().FocusAsync();

        // Assert: the page was drawn again since, with the same IsFocused="true".
        watch.Find<Label>("Reps: True").ShouldNotBeNull();
        watch.Find<Stepper>().IsFocused.ShouldBeTrue();
        watch.Find<Slider>().IsFocused.ShouldBeFalse();
    }

    [Fact]
    public async Task IsFocused_ThatThePageChanges_GivesAndTakesTheCrown()
    {
        // Arrange
        await using var watch = await StartAsync();

        // Act
        await watch.Find<Button>("Focus").TapAsync();
        var isFocused = watch.Find<Stepper>().IsFocused;
        await watch.Find<Button>("Unfocus").TapAsync();

        // Assert
        isFocused.ShouldBeTrue();
        watch.Find<Stepper>().IsFocused.ShouldBeFalse();
    }

    [Fact]
    public async Task IsFocused_ThatThePageGivesAgain_AfterTheUserTookTheCrown()
    {
        // Arrange
        await using var watch = await StartAsync();
        await watch.Find<Button>("Focus").TapAsync();
        await watch.Find<DigitalCrownRotation>().FocusAsync();
        watch.Find<Label>("Reps: False").ShouldNotBeNull();

        // Act
        await watch.Find<Button>("Focus").TapAsync();

        // Assert
        watch.Find<Stepper>().IsFocused.ShouldBeTrue();
    }

    [Fact]
    public async Task OnIdle_ComesAfterTheLastChange()
    {
        // Arrange
        await using var watch = await StartAsync();

        // Act
        await watch.Find<DigitalCrownRotation>().SetValueAsync(12);

        // Assert
        watch.Find<Label>("Saved: 12").ShouldNotBeNull();
    }

    [Fact]
    public async Task CrownOptions_AreSentUnlessTheyAreTheDefault()
    {
        // Act
        var crown = await SingleControl.RenderAsync(typeof(DigitalCrownRotation), new()
        {
            [nameof(DigitalCrownRotation.Sensitivity)] = CrownSensitivity.Low,
            [nameof(DigitalCrownRotation.IsContinuous)] = true,
            [nameof(DigitalCrownRotation.IsHapticFeedbackEnabled)] = false,
            [nameof(DigitalCrownRotation.OnIdle)] = EventCallback.Factory.Create(this, () => { }),
        });
        var plain = await SingleControl.RenderAsync(typeof(DigitalCrownRotation), []);

        // Assert
        crown.Attribute("Sensitivity").ShouldBe("Low");
        crown.Attribute("IsContinuous").ShouldBe("true");
        crown.Attribute("IsHapticFeedbackEnabled").ShouldBe("false");
        crown.Events.ShouldContainKey("idle");
        plain.Attributes.Keys.ShouldNotContain(name => name == "Sensitivity" || name == "IsContinuous" || name == "IsHapticFeedbackEnabled");
        plain.Events.ShouldNotContainKey("idle");
    }

    // At step 1 the crown goes from 0 to 10 and on to 0 again, with half of the usual sensitivity.
    [Theory]
    [InlineData("wearos")]
    [InlineData("watchos")]
    public void Preview_TurnsTheControlWithTheFocus(string platform)
    {
        // Arrange
        using var page = PreviewPage.OpenGolden(platform, "digitalcrownrotation", steps: 2);
        page.Evaluate("""
            function turn(notches) {
                const control = crownOf(shownScreen());
                turnControl(control, { deltaMode: WheelEvent.DOM_DELTA_PIXEL, deltaY: notches * 100, preventDefault() {} });
                return String(control.element.ownValue);
            }
            'ready'
            """);

        // Act
        var forward = page.Evaluate("turn(4)");
        var back = page.Evaluate("turn(-6)");
        var tooLittle = page.Evaluate("turn(-1)");
        var enough = page.Evaluate("turn(-1)");

        // Assert
        (forward, back, tooLittle, enough).ShouldBe(("2", "10", "10", "9"));
    }

    private static Task<TestWatch> StartAsync()
    {
        return TestWatch.StartAsync(() => WatchiousApp.CreateBuilder().UseWatchiousApp<FocusPage>().Build());
    }
}
