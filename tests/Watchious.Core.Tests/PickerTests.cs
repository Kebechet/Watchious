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
}
