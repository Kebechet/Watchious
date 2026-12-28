using System.Text.Json;
using System.Text.Json.Nodes;
using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// The app's complications and cards beside the preview's watch: glance.js.
public sealed class PreviewGlanceTests
{
    private const long Now = 1_795_543_200_000;

    // The classes and the texts of an element and of all in it.
    private const string Describe = """
        function describe(element) {
            const inner = element.childNodes.length > 0 ? `(${element.childNodes.map(describe).join(" ")})` : `:${element.textContent ?? ""}`;
            return (element.className || element.tag) + inner;
        }
        """;

    // One place in a line.
    private const string Places = $$"""
        (() => {
            const describe = {{Describe}};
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
            page.Evaluate($"window.watchiousGlance.showComplication({{ id: '{id}', platform: 'wearos', types: ['ShortText'], data: '{Data}' }}); ''");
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
        page.Reload("glance.js");

        // Act
        Show(page, "wearos", ["ShortText"], """{"text":{"text":"now"}}""", $$$"""{"text":{"text":"later"},"start":{{{Now + 60_000}}}}""");
        var atFirst = page.Evaluate(Places);
        page.Evaluate($"Date.now = () => {Now + 60_000}; window.everySecond(); ''");

        // Assert
        atFirst.ShouldEndWith("(text:now)");
        page.Evaluate(Places).ShouldEndWith("(text:later)");
    }

    [Fact]
    public void Timeline_IsSteppedThrough()
    {
        // Arrange
        using var page = new PreviewPage("wearos");
        Show(page, "wearos", ["RangedValue"],
            """{"text":{"text":"60 %"},"value":60,"from":0,"through":100}""",
            $$$"""{"text":{"text":"{0}","end":{{{Now + 120_000}}}},"value":80,"from":0,"through":100,"start":{{{Now + 60_000}}}}""");

        // Act
        var steps = new[] { "", "2", "2", "2", "0", "0", "0" }.Select(button => StepAndRead(page, "complications", button)).ToList();

        // Assert
        steps.ShouldBe(
        [
            "Now text:60 %",
            // The second entry, and then the end of its countdown.
            "+1:00 text:01:00",
            "+2:00 text:00:00",
            "+2:00 text:00:00",
            "+1:00 text:01:00",
            "Now text:60 %",
            "Now text:60 %",
        ]);
    }

    [Fact]
    public void Slider_ShowsAnyLaterTime_UntilSomethingNewComes()
    {
        // Arrange
        using var page = new PreviewPage("watchos");
        var entry = $$$"""{"text":{"text":"{0}","end":{{{Now + 3_600_000}}}}}""";
        Show(page, "watchos", ["ShortText"], entry);
        const string Slider = "document.getElementById('complications').childNodes[0].childNodes[2].childNodes[1]";

        // Act
        page.Evaluate($"{Slider}.value = '1800'; {Slider}.oninput(); ''");
        var later = StepAndRead(page, "complications", "");
        Show(page, "watchos", ["ShortText"], entry);

        // Assert
        page.Evaluate($"{Slider}.max.toString()").ShouldBe("3660");
        later.ShouldBe("+30:00 text:30:00");
        StepAndRead(page, "complications", "").ShouldBe("Now text:1:00:00");
    }

    [Theory]
    [InlineData("", false)]
    [InlineData(""","start":1000""", false)]
    [InlineData(""","start":1795543260000""", true)]
    public void Slider_IsThereOnlyForSomethingLater(string start, bool isThere)
    {
        // Arrange
        using var page = new PreviewPage("wearos");

        // Act
        Show(page, "wearos", ["ShortText"], $$$"""{"text":{"text":"6.2k"}{{{start}}}}""");

        // Assert
        page.Evaluate("document.getElementById('complications').childNodes[0].childNodes[2].hidden.toString()").ShouldBe(isThere ? "false" : "true");
    }

    [Fact]
    public void Clear_LeavesNothingOfTheLastApp()
    {
        // Arrange
        using var page = new PreviewPage("wearos");
        Show(page, "wearos", ["ShortText"], """{"text":{"text":"6.2k"}}""");
        ShowCard(page, "wearos", "steps", """{"entries":[{"title":{"text":"Steps"}}]}""", Now);
        const string Shown = """
            ["complications", "cards"].map((id) => document.getElementById(id)).map((part) => `${part.childNodes.length} ${part.hidden}`).join()
            """;

        // Act
        var before = page.Evaluate(Shown);
        page.Evaluate("window.watchiousGlance.clear(); ''");

        // Assert
        before.ShouldBe("1 false,1 false");
        page.Evaluate(Shown).ShouldBe("0 true,0 true");
    }

    [Fact]
    public void RightToLeft_TurnsOnlyWhatIsOnTheAppleWatch()
    {
        // Arrange
        using var page = new PreviewPage("watchos");
        Show(page, "watchos", ["ShortText"], """{"text":{"text":"6.2k"}}""");
        ShowCard(page, "watchos", "steps", """{"entries":[{"title":{"text":"Steps"}}]}""", Now);
        const string Directions = """
            [
                document.getElementById("complications").childNodes[0].childNodes[1].childNodes[0].dir,
                ...document.getElementById("cards").childNodes[0].childNodes[1].childNodes.map((figure) => figure.childNodes[1].dir),
            ].join()
            """;

        // Act
        var before = page.Evaluate(Directions);
        page.Evaluate("window.watchiousGlance.turn(true); ''");

        // Assert
        before.ShouldBe("ltr,ltr,ltr");
        page.Evaluate(Directions).ShouldBe("rtl,rtl,ltr");
    }

    [Fact]
    public void Tap_TellsTheRoute()
    {
        // Arrange
        using var page = new PreviewPage("wearos");
        page.Evaluate("window.watchiousGlance.onTap((route) => (window.tapped = String(route))); ''");

        // Act
        Show(page, "wearos", ["ShortText"], """{"text":{"text":"6.2k"},"route":"/steps"}""");
        page.Evaluate("document.getElementById('complications').childNodes[0].childNodes[1].childNodes[0].onclick(); ''");

        // Assert
        page.Evaluate("window.tapped").ShouldBe("/steps");
    }

    [Theory]
    [InlineData("wearos")]
    [InlineData("watchos")]
    public void Cards_ShowAllThatTheirWatchShows(string platform)
    {
        // Arrange
        using var page = new PreviewPage(platform);
        var isTile = platform == "wearos";
        var recorded = File.ReadAllText(Path.Combine(HostCoverageTests.FindRepositoryRoot(), "tests", "glance", "cards.json"));
        var cards = JsonNode.Parse(recorded)!["entries"]!.AsArray();

        // Act
        var drawn = cards.Select((card, number) =>
        {
            var data = new JsonObject { ["entries"] = new JsonArray(card!.DeepClone()) }.ToJsonString();
            ShowCard(page, platform, $"c{number}", data, Now + number * 60_000);
            return page.Evaluate($"({Describe})(document.getElementById('cards').childNodes[{number}].childNodes[1].childNodes[0].childNodes[1])");
        }).ToList();

        // Assert
        drawn.ShouldBe(isTile
            ?
            [
                "tile(title:Steps content(row(icon material-icon:apps)))",
                "tile(title:Steps content(value(ring-box(svg(circle: circle:) icon material-icon directional:directions_walk) column(text:6,240 body:of 10,000))) "
                    + "actions count-2(action(icon material-icon:play_arrow) action(icon material-icon:bar_chart)))",
                "tile(title:Break content(row(icon material-icon:free_breakfast body:Back in 0:00)) actions count-1(action(text:End it)))",
                "tile(title:Žilina content(row of-rows(icon material-icon:wb_sunny text:Today row-value:21°) "
                    + "row of-rows(icon material-icon:bolt text:Tomorrow, a storm in the evening row-value:17°) "
                    + "row of-rows(icon picture: text:Sunset row-value:1:33:00)))",
                "tile(title:Weather content(row(icon picture: body:Sunny, in the evening rain and a strong wind from the north, with up to 60 km/h)))",
                "tile(title:Heart rate content(value(ring-box(svg(circle: circle:)) column(text:72))) actions count-1(action(icon material-icon:favorite)))",
            ]
            :
            [
                "smart-stack(content(row(title:Steps)))",
                "smart-stack(content(row(title:Steps) value(ring-box(svg(circle: circle:) icon material-icon directional:directions_walk) column(text:6,240 body:of 10,000))) "
                    + "actions count-2(action(icon material-icon:play_arrow) action(icon symbol-name:chart.bar.fill)))",
                "smart-stack(content(row(icon symbol-name:cup.and.saucer.fill title:Break) row(body:Back in 0:00)) actions count-1(action(text:End it)))",
                "smart-stack(content(row(title:Žilina) row of-rows(icon material-icon:wb_sunny text:Today row-value:21°) "
                    + "row of-rows(icon material-icon:bolt text:Tomorrow, a storm in the evening row-value:17°) "
                    + "row of-rows(icon picture: text:Sunset row-value:1:33:00)))",
                "smart-stack(content(row(icon picture: title:Weather) row(body:Sunny, in the evening rain and a strong wind from the north, with up to 60 km/h)))",
                "smart-stack(content(row(title:Heart rate) value(ring-box(svg(circle: circle:)) column(text:72))) actions count-1(action(icon material-icon:favorite)))",
            ]);
    }

    [Theory]
    [InlineData("wearos", "Tile,Smart Stack")]
    [InlineData("watchos", "Smart Stack,Tile")]
    public void Card_IsThereForBothWatches_TheChosenOneFirst(string platform, string expected)
    {
        // Arrange
        using var page = new PreviewPage(platform);

        // Act
        ShowCard(page, platform, "steps", """{"entries":[{"title":{"text":"Steps"}}]}""", Now);

        // Assert
        page.Evaluate("document.getElementById('cards').childNodes[0].childNodes[1].childNodes.map((figure) => figure.childNodes[0].textContent).join()")
            .ShouldBe(expected);
    }

    [Fact]
    public void Card_SaysWhenTheSmartStackShowsItByItself()
    {
        // Arrange
        using var page = new PreviewPage("watchos");
        const string Entries = """
            "entries":[{"title":{"text":"Steps"}}]
            """;
        const string Read = "(({ textContent, hidden }) => `${hidden} ${textContent}`)(document.getElementById('cards').childNodes[0].childNodes[3])";
        // The time zone and the language are the browser's.
        page.Evaluate("Date.prototype.toLocaleString = function () { return this.toISOString().slice(11, 16); }; ''");

        // Act
        ShowCard(page, "watchos", "steps", $$$"""{{{{Entries}}}}""", Now);
        var without = page.Evaluate(Read);
        ShowCard(page, "watchos", "steps", $$$"""
            {{{{Entries}}},"relevantWhen":[{"kind":"time","start":{{{Now}}},"end":{{{Now + 1_200_000}}},"priority":"high"},{"kind":"time","start":{{{Now}}},"end":{{{Now}}}},
            {"kind":"place","latitude":48.1435,"longitude":17.1077,"meters":150},{"kind":"home"},{"kind":"headphones"}]}
            """, Now);

        // Assert
        without.ShouldBe("true ");
        page.Evaluate(Read).ShouldBe("false The Smart Stack shows it by itself from 18:00 to 18:20 (high priority), from 18:00 to 18:00, "
            + "within 150 m of 48.1435, 17.1077, at home, with headphones");
    }

    [Fact]
    public void Cards_CanBeRelevantInEverySituationThatTheAppCanName()
    {
        // Arrange
        using var page = new PreviewPage("watchos");
        var recorded = File.ReadAllText(Path.Combine(HostCoverageTests.FindRepositoryRoot(), "tests", "glance", "cards.json"));

        // Act
        ShowCard(page, "watchos", "steps", recorded, Now);

        // Assert
        var text = page.Evaluate("document.getElementById('cards').childNodes[0].childNodes[3].textContent");
        text.ShouldNotContain("undefined");
        text.ShouldContain("at home, at work, at school, on the way to work or back, at wake-up, at bedtime, during a workout, with headphones");
    }

    [Fact]
    public void TapOnACardAndOnItsButtons_TellsTheRoute()
    {
        // Arrange
        using var page = new PreviewPage("wearos");
        page.Evaluate("window.tapped = []; window.watchiousGlance.onTap((route) => window.tapped.push(String(route))); ''");
        const string Data = """{"entries":[{"title":{"text":"Steps"},"route":"/steps","buttons":[{"text":"Walk","route":"/walk"},{"text":"Week","route":"/week"}]}]}""";

        // Act
        ShowCard(page, "wearos", "steps", Data, Now);
        page.Evaluate("""
            (() => {
                const [, content, actions] = document.getElementById("cards").childNodes[0].childNodes[1].childNodes[0].childNodes[1].childNodes;
                [content, ...actions.childNodes].forEach((button) => button.onclick());
                return "";
            })()
            """);

        // Assert
        page.Evaluate("window.tapped.join()").ShouldBe("/steps,/walk,/week");
    }

    // Presses a button beside the slider, if any: 0 goes back and 2 to what comes next.
    private static string StepAndRead(PreviewPage page, string container, string button)
    {
        var time = $"document.getElementById('{container}').childNodes[0].childNodes[2].childNodes";
        if (button.Length > 0)
        {
            page.Evaluate($"{time}[{button}].onclick(); ''");
        }

        var shown = page.Evaluate(Places);
        return page.Evaluate($"{time}[3].textContent") + " " + shown[shown.LastIndexOf("text:", StringComparison.Ordinal)..].TrimEnd(')');
    }

    private static void ShowCard(PreviewPage page, string platform, string id, string data, long now)
    {
        var message = JsonSerializer.Serialize(new { id, platform, data });
        page.Evaluate($"Date.now = () => {now}; window.watchiousGlance.showCard({message}); ''");
    }

    private static void Show(PreviewPage page, string platform, string[] types, params string[] entries)
    {
        var data = $$"""{"stamp":"","entries":[{{string.Join(",", entries)}}]}""";
        var message = JsonSerializer.Serialize(new { id = "heart_rate", platform, types, data });
        page.Evaluate($"Date.now = () => {Now}; window.watchiousGlance.showComplication({message}); ''");
    }
}
