using Microsoft.AspNetCore.Components;
using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

public class PickerTests
{
    private const string PickersOfTheScreen = "[...nodes.values()].filter((node) => node.type === 'Picker')";

    [Theory]
    [InlineData(PickerStyle.Automatic, null)]
    [InlineData(PickerStyle.Wheel, "Wheel")]
    [InlineData(PickerStyle.NavigationLink, "NavigationLink")]
    public async Task Style_IsSentUnlessTheWatchDecides(PickerStyle style, string? expected)
    {
        // Act
        var picker = await SingleControl.RenderAsync(typeof(Picker), new Dictionary<string, object?> { [nameof(Picker.Style)] = style });

        // Assert
        picker.Attributes.GetValueOrDefault("Style").ShouldBe(expected);
    }

    [Fact]
    public async Task Pickers_OfAGroup_AreTurnedOnTheirOwn()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(() => WatchiousApp.CreateBuilder().UseWatchiousApp<PickerGroupPage>().Build());

        // Act
        await watch.Find<Picker>("Reps").SelectAsync("10");
        await watch.Find<Picker>("kg").SelectAsync("22.5");

        // Assert
        watch.Find<Label>("10 × 22.5").ShouldNotBeNull();
    }

    // The first page has a List with a row, one without a name, a colored one, a wheel and a placeholder, and the last one a group.
    [Theory]
    [InlineData("wearos", 1, "true,true,true,false,true")]
    [InlineData("watchos", 1, "true,true,true,false,true")]
    [InlineData("wearos", 3, "true,true,true,true,true")]
    [InlineData("watchos", 4, "true,true")]
    [InlineData("wearos", 5, "false,false")]
    [InlineData("watchos", 7, "false,false,false")]
    public void Preview_ShowsARowWhereTheWatchesDo(string platform, int steps, string expected)
    {
        // Act
        using var page = PreviewPage.OpenGolden(platform, "pickers", steps);

        // Assert
        page.Evaluate($"{PickersOfTheScreen}.map((node) => node.element.classList.contains('as-row')).join()").ShouldBe(expected);
    }

    [Fact]
    public void Preview_WritesTheChosenOptionIntoTheRow()
    {
        // Act
        using var page = PreviewPage.OpenGolden("wearos", "pickers", steps: 2);

        // Assert
        page.Evaluate($"{PickersOfTheScreen}.map((node) => node.element.text.textContent + ':' + node.element.setting.textContent).join()")
            .ShouldBe("Units:Miles,Miles:,Colored:Miles,Reps:12,Loading:Kilometers");
    }

    // A page can refuse an option, or answer slower than the user turns.
    [Theory]
    [InlineData("wearos")]
    [InlineData("watchos")]
    public void Preview_ShowsThePagesOptionAfterARest(string platform)
    {
        // Arrange
        using var page = OpenWheel(platform);

        // Act
        var turned = page.Evaluate("turn(1)");
        var answered = page.Evaluate("answer(0)");
        var rested = page.Evaluate("rest()");
        var chosen = page.Evaluate("choose(2)");
        var restedAgain = page.Evaluate("rest()");
        var ofThePage = page.Evaluate("answer(2)");

        // Assert
        new[] { turned, answered, rested, chosen, restedAgain, ofThePage }.ShouldBe(["1", "1", "0", "2", "0", "2"]);
        page.Evaluate("sent.join()").ShouldBe("selected=1,selected=2");
    }

    [Fact]
    public void Preview_ShowsThePagesOptionOfOtherItemsAtOnce()
    {
        // Arrange
        using var page = OpenWheel("wearos");
        page.Evaluate("turn(1)");

        // Act
        var shown = page.Evaluate("wheel.attributes.set('Items', 'One\\nTwo\\nThree\\nFour'); answer(3)");

        // Assert
        shown.ShouldBe("3");
    }

    [Fact]
    public void Preview_ShowsThePagesDurationAfterARest()
    {
        // Arrange
        using var page = PreviewPage.OpenGolden("wearos", "date-pickers", steps: 1);
        page.Evaluate($$"""
            {{Rests}}
            window.pause = [...nodes.values()].find((node) => attribute(node, 'Text') === 'Pause');
            const [, minutes, seconds] = pause.element.parts;
            const shown = () => `${minutes.selectedIndex}:${seconds.selectedIndex}`;
            'ready'
            """);

        // Act
        var chosen = page.Evaluate("minutes.selectedIndex = 4; minutes.onchange(); shown()");
        var answered = page.Evaluate("render(pause); shown()");
        var rested = page.Evaluate("rest()");

        // Assert
        (chosen, answered, rested).ShouldBe(("4:30", "4:30", "1:30"));
        page.Evaluate("sent.join()").ShouldBe("selected=270");
    }

    // Lets the test end the rest itself.
    private const string Rests = """
        window.rests = new Map();
        window.setTimeout = (callback) => { rests.set(rests.size + 1, callback); return rests.size; };
        window.clearTimeout = (id) => { if (rests.has(id)) { rests.set(id, () => {}); } };
        window.sent = [];
        send = (node, name, value) => sent.push(`${name}=${value}`);
        function rest() {
            const due = [...rests.values()];
            rests.clear();
            due.forEach((callback) => callback());
            return shown();
        }
        """;

    private static PreviewPage OpenWheel(string platform)
    {
        var page = PreviewPage.OpenGolden(platform, "pickers", steps: 1);
        page.Evaluate($$"""
            {{Rests}}
            window.wheel = {{PickersOfTheScreen}}.find((node) => !isPickerRow(node));
            wheel.attributes.set('SelectedIndex', '0');
            render(wheel);
            const shown = () => String(wheel.element.select.selectedIndex);
            function turn(notches) {
                turnControl(wheel, { deltaMode: WheelEvent.DOM_DELTA_PIXEL, deltaY: notches * 100, preventDefault() {} });
                return shown();
            }
            function choose(index) {
                wheel.element.select.selectedIndex = index;
                wheel.element.select.onchange();
                return shown();
            }
            function answer(index) {
                wheel.attributes.set('SelectedIndex', String(index));
                render(wheel);
                return shown();
            }
            'ready'
            """);
        return page;
    }
}
