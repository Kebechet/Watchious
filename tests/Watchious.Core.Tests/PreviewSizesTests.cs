using Microsoft.AspNetCore.Components;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

// SwiftUI has own sizes for each Apple Watch, which preview.js has from the simulators.
public sealed class PreviewSizesTests
{
    [Fact]
    public void AppleWatches_AllHaveTheSameKindsOfSizes()
    {
        // Arrange
        using var page = new PreviewPage("watchos");

        // Act
        var sizes = page.Evaluate("watches.map((watch) => Object.keys(controlSizes[watch.id] ?? {}).join(' ')).join('\\n')");
        var unused = page.Evaluate("Object.keys(controlSizes).filter((id) => !watches.some((watch) => watch.id === id)).join(' ')");

        // Assert
        sizes.Split('\n').Distinct().ShouldBe(["gap button row ring bar stepper number corner toolbar"]);
        unused.ShouldBe("");
    }

    [Theory]
    [InlineData("40mm", "45px", "4px")]
    [InlineData("46mm", "52.5px", "5px")]
    [InlineData("ultra4", "55.5px", "5px")]
    public void PickedAppleWatch_HasItsOwnSizes(string id, string button, string gap)
    {
        // Arrange
        using var page = new PreviewPage("watchos");

        // Act
        var sizes = page.Evaluate($"""
            shownWatch = watches.find((watch) => watch.id === "{id}");
            showWatch();
            watch.style["--control-button"] + " " + watch.style["--control-gap"];
            """);

        // Assert
        sizes.ShouldBe($"{button} {gap}");
    }

    [Theory]
    [InlineData("xSmall", 42)]
    [InlineData("Large", 42)]
    [InlineData("AX3", 63)]
    public void Ring_GrowsWithALargerText(string textSize, int expected)
    {
        // Arrange
        using var page = new PreviewPage("watchos");

        // Act
        var size = page.Evaluate($"""
            shownWatch = watches.find((watch) => watch.id === "40mm");
            pickedTextSize = "{textSize}";
            showWatch();
            showTextSize();
            String(Math.round(parseFloat(watch.style["--control-ring"]) * watch.style["--ring-scale"]));
            """);

        // Assert
        size.ShouldBe($"{expected}");
    }

    [Fact]
    public async Task Column_OnAnAppleWatch_HasTheSpaceThatSwiftUIChooses()
    {
        // Arrange
        using var page = await OpenAsync<PreviewColumnPage>("watchos");

        // Act
        var gaps = page.Evaluate("""
            [...nodes.values()].filter((node) => ["VStack", "Grid"].includes(node.type) && node.parent.type !== "VStack")
                .map((column) => column.children.filter((child) => child.type !== "#text").flatMap((child) => (child.type === "GridRow" ? child.children : [child])).map(describe).join("\n")).join("\n\n");

            function describe(node) {
                return `${node.type}: ${node.element.style["--gap-above"] ?? "none"}`;
            }
            """);

        // Assert
        gaps.ShouldBe("""
            Label: 0px
            Label: 0px
            Button: calc(1px + 0.243 * var(--text-16))
            Button: var(--control-gap)
            Label: calc(0.24 * var(--text-20))
            Label: calc(1px + 0.243 * var(--text-20))
            Toggle: calc(1px + 0.243 * var(--text-17))
            Button: calc(1px + 0.243 * var(--text-17))
            Stepper: calc(var(--control-gap) + 8px)
            Image: calc(0.24 * var(--text-17))
            HStack: max(0px, calc(1px + 0.243 * var(--text-17)))
            Label: none
            Label: max(0px, calc(0.24 * 40px))
            Button: calc(1px + 0.243 * 40px)

            Label: 0px
            Button: 0px

            Label: 0px
            Button: 0px
            Label: max(0px, var(--control-gap))
            Button: max(0px, var(--control-gap))
            Button: max(calc(1px + 0.243 * var(--text-17)), var(--control-gap))
            """.ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task Column_OnWearOS_HasOneSpacing()
    {
        // Arrange
        using var page = await OpenAsync<PreviewColumnPage>("wearos");

        // Act
        var gaps = page.Evaluate("""
            const columns = [...nodes.values()].filter((node) => node.type === "VStack");
            [...nodes.values()].filter((node) => node.element?.style?.["--gap-above"] !== undefined).length + " " + columns.map((column) => column.element.style.gap).join(" ");
            """);

        // Assert
        gaps.ShouldBe("0 4px 7px");
    }

    [Fact]
    public async Task SectionWithoutHeader_StartsLower()
    {
        // Arrange
        using var page = await OpenAsync<PreviewSectionsPage>("watchos");

        // Act
        var rows = page.Evaluate("""
            const list = [...nodes.values()].find((node) => node.type === "List");
            list.element.childNodes.filter((row) => !row.childNodes.some((child) => child.classList?.contains("invisible"))).map((row) => `${row.className}${row.classList.contains("row") ? `: ${text(row)}` : ""}`).join("\n");

            function text(element) {
                return element.childNodes.length === 0 ? element.textContent ?? "" : element.childNodes.map(text).join("");
            }
            """);

        // Assert
        rows.ShouldBe("""
            row: First
            row: Second
            section-header
            row: In a section
            row section-start: Without a header
            row: Its second
            row section-start: After a section
            row: And after it
            """.ReplaceLineEndings("\n"));
    }

    [Theory]
    [InlineData(100, "card-heading")]
    [InlineData(60, "card-heading stacked")]
    public void CardsTime_WithoutRoom_IsAboveTheTitle(int space, string expected)
    {
        // Arrange
        using var page = new PreviewPage("watchos");

        // Act
        var look = page.Evaluate($$"""
            const heading = element("div", "card-heading");
            heading.append(part("icon", 20), part("card-title", 30), part("card-time", 25));
            Object.defineProperty(heading, "clientWidth", { value: {{space}} });
            placeTime(heading);
            heading.className;

            function part(name, width) {
                const element = document.createElement("span");
                element.className = name;
                element.getBoundingClientRect = () => ({ width });
                return element;
            }
            """);

        // Assert
        look.ShouldBe(expected);
    }

    [Theory]
    [InlineData(25, "")]
    [InlineData(44, "15px")]
    public void Text_IsSmaller_OnlyWhenALineIsCut(int height, string expected)
    {
        // Arrange
        using var page = new PreviewPage("watchos");

        // Act
        var size = page.Evaluate($$"""
            const text = document.createElement("span");
            window.getComputedStyle = () => ({ fontSize: text.style.fontSize || "20px" });
            Object.defineProperty(text, "clientHeight", { get: () => 24 });
            Object.defineProperty(text, "scrollHeight", { get: () => (parseFloat(text.style.fontSize || "20px") <= 15 ? 25 : {{height}}) });
            showAllLines(text, 12);
            text.style.fontSize ?? "";
            """);

        // Assert
        size.ShouldBe(expected);
    }

    [Theory]
    [InlineData("watchos", "spinner, label note")]
    [InlineData("wearos", "label note, spinner")]
    public async Task TextOfASpinner_IsWhereTheWatchHasIt(string platform, string expected)
    {
        // Arrange
        using var page = await OpenAsync<PreviewSpinnerPage>(platform);

        // Act
        var parts = page.Evaluate("[...nodes.values()].find((node) => node.type === 'ProgressView').element.childNodes.map((part) => part.className).join(', ')");

        // Assert
        parts.ShouldBe(expected);
    }

    private static async Task<PreviewPage> OpenAsync<TPage>(string platform)
        where TPage : IComponent
    {
        var host = new GoldenHost("Sizes");
        await using var app = WatchiousApp.CreateBuilder().UseWatchiousApp<TPage>().Build();
        await app.StartAsync(host);
        var page = new PreviewPage(platform);
        foreach (var batch in GoldenFile.Parse(host.Text))
        {
            page.Apply(batch.Patches).ShouldBeNull();
        }

        return page;
    }
}
