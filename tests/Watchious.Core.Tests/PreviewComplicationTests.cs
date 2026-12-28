using System.Text.Json;
using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// The preview page's watch face: complications.js.
public sealed class PreviewComplicationTests
{
    private const long Now = 1_795_543_200_000;

    // The classes and the texts of all places, one place in a line.
    private const string Places = """
        (() => {
            const describe = (element) => (element.className || element.tag)
                + (element.childNodes.length > 0 ? `(${element.childNodes.map(describe).join(" ")})` : `:${element.textContent ?? ""}`);
            const sections = document.getElementById("complications").childNodes;
            return sections.flatMap((section) => section.childNodes[1].childNodes).map(describe).join("\n");
        })()
        """;

    [Fact]
    public void WearOS_ShowsEachTypeOfTheProject()
    {
        // Arrange
        using var page = new PreviewPage("wearos");

        // Act
        Show(page, "wearos", ["ShortText", "LongText", "RangedValue", "Icon"],
            """{"text":{"text":"6.2k"},"title":{"text":"Steps"},"longText":{"text":"6,240 steps"},"value":6240,"from":0,"through":10000,"icon":"Walk"}""");

        // Assert
        page.Evaluate(Places).Split('\n').ShouldBe(
        [
            "place wearos shorttext(icon material-icon directional:directions_walk text:6.2k)",
            "place wearos longtext(icon material-icon directional:directions_walk column(title:Steps long-text:6,240 steps))",
            "place wearos rangedvalue(svg(circle: circle:) icon material-icon directional:directions_walk text:6.2k)",
            "place wearos icon(icon material-icon directional:directions_walk)",
        ]);
    }

    [Fact]
    public void AppleWatch_ShowsThePlacesOfTheTypes()
    {
        // Arrange
        using var page = new PreviewPage("watchos");

        // Act
        Show(page, "watchos", ["ShortText", "LongText", "GoalProgress"],
            """{"text":{"text":"6.2k"},"longText":{"text":"6,240 steps"},"value":12000,"from":0,"through":10000,"icon":"Walk","appleSymbol":"figure.walk"}""");

        // Assert
        page.Evaluate(Places).Split('\n').ShouldBe(
        [
            "place watchos circular(svg(circle: circle:) icon symbol-name:figure.walk text:6.2k)",
            "place watchos corner(icon symbol-name:figure.walk label(text:6.2k bar(filled:)))",
            "place watchos rectangular(row(icon symbol-name:figure.walk title:Heart rate) long-text:6,240 steps bar(filled:))",
            "place watchos inline(icon symbol-name:figure.walk long-text:6,240 steps)",
        ]);
    }

    [Fact]
    public void Complications_HaveTheSameOrder_WhicheverComesFirst()
    {
        // Arrange
        using var page = new PreviewPage("wearos");
        const string Data = """{"entries":[{"text":{"text":"1"}}]}""";

        // Act
        foreach (var id in new[] { "taps", "break", "steps" })
        {
            page.Evaluate($"window.watchiousComplications.show({{ id: '{id}', platform: 'wearos', types: ['ShortText'], data: '{Data}' }}); ''");
        }

        // Assert
        page.Evaluate("document.getElementById('complications').childNodes.map((section) => section.childNodes[0].textContent).join()")
            .ShouldBe("Break,Steps,Taps");
    }

    [Theory]
    [InlineData("wearos", 155, "02:35")]
    [InlineData("watchos", 155, "2:35")]
    [InlineData("wearos", 14_520, "4:02")]
    [InlineData("watchos", 14_520, "4:02:00")]
    [InlineData("wearos", 273_600, "3d 4h")]
    [InlineData("watchos", 273_600, "76:00:00")]
    [InlineData("wearos", -60, "00:00")]
    [InlineData("watchos", -60, "0:00")]
    public void TimeThatIsLeft_IsCountedAsOnTheWatch(string platform, int seconds, string expected)
    {
        // Arrange
        using var page = new PreviewPage(platform);

        // Act
        Show(page, platform, ["ShortText"], $$$"""{"text":{"text":"in {0}","end":{{{Now + seconds * 1000L}}}}}""");

        // Assert
        page.Evaluate(Places).ShouldContain($"text:in {expected}");
    }

    [Fact]
    public void Entry_ShowsFromItsStart()
    {
        // Arrange
        using var page = new PreviewPage("wearos");
        page.Evaluate("window.setInterval = (action) => { window.everySecond = action; return ''; }; ''");
        page.Reload("complications.js");

        // Act
        Show(page, "wearos", ["ShortText"], """{"text":{"text":"now"}}""", $$$"""{"text":{"text":"later"},"start":{{{Now + 60_000}}}}""");
        var atFirst = page.Evaluate(Places);
        page.Evaluate($"Date.now = () => {Now + 60_000}; window.everySecond(); ''");

        // Assert
        atFirst.ShouldEndWith("(text:now)");
        page.Evaluate(Places).ShouldEndWith("(text:later)");
    }

    [Fact]
    public void Tap_TellsTheRoute()
    {
        // Arrange
        using var page = new PreviewPage("wearos");
        page.Evaluate("window.watchiousComplications.onTap((route) => (window.tapped = String(route))); ''");

        // Act
        Show(page, "wearos", ["ShortText"], """{"text":{"text":"6.2k"},"route":"/steps"}""");
        page.Evaluate("document.getElementById('complications').childNodes[0].childNodes[1].childNodes[0].onclick(); ''");

        // Assert
        page.Evaluate("window.tapped").ShouldBe("/steps");
    }

    private static void Show(PreviewPage page, string platform, string[] types, params string[] entries)
    {
        var data = $$"""{"stamp":"","entries":[{{string.Join(",", entries)}}]}""";
        var message = JsonSerializer.Serialize(new { id = "heart_rate", platform, types, data });
        page.Evaluate($"Date.now = () => {Now}; window.watchiousComplications.show({message}); ''");
    }
}
