using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

public class ControlsTests
{
    [Fact]
    public async Task List_SendsItsRowsAsChildren()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;

        // Act
        var list = host.LastTree.Single("List");

        // Assert
        list.VisibleChildren.ShouldHaveSingleItem().Content.ShouldBe("Row");
    }

    [Fact]
    public async Task ProgressView_ClampsTheValueAndLeavesItOutWhenIndeterminate()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;

        // Act
        var progressViews = host.LastTree.Descendants().Where(node => node.Type == "ProgressView").ToList();

        // Assert
        progressViews[0].Attribute("Value").ShouldBe("1");
        progressViews[0].Attribute("Text").ShouldBe("Upload");
        progressViews[0].Attribute("Style").ShouldBe("Automatic");
        progressViews[1].Attributes.ShouldNotContainKey("Value");
    }

    [Fact]
    public async Task Picker_SendsItemsOnSeparateLines()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;

        // Act
        var picker = host.LastTree.Single("Picker");

        // Assert
        picker.Attribute("Items").ShouldBe("a\nb\nc d");
        picker.Attribute("SelectedIndex").ShouldBe("1");
        picker.Attribute("Text").ShouldBe("Reps");
    }

    [Fact]
    public async Task Picker_Selected_UpdatesTheBoundIndex()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var picker = host.LastTree.Single("Picker");

        // Act
        await app.DispatchEventAsync(picker.Events["selected"], "selected", "2");

        // Assert
        picker.Attribute("SelectedIndex").ShouldBe("2");
        host.LastTree.Descendants().ShouldContain(node => node.Content == "Selected: c\nd");
    }

    [Theory]
    [InlineData("3")]
    [InlineData("-1")]
    [InlineData("two")]
    public async Task Picker_SelectedOutOfRange_IsIgnored(string index)
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var picker = host.LastTree.Single("Picker");

        // Act
        await app.DispatchEventAsync(picker.Events["selected"], "selected", index);

        // Assert
        picker.Attribute("SelectedIndex").ShouldBe("1");
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task TextField_Changed_UpdatesTheBoundText()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var textField = host.LastTree.Single("TextField");
        textField.Attribute("Text").ShouldBe("");
        textField.Attribute("Placeholder").ShouldBe("Name");

        // Act
        await app.DispatchEventAsync(textField.Events["changed"], "changed", "Ada");

        // Assert
        textField.Attribute("Text").ShouldBe("Ada");
        host.LastTree.Descendants().ShouldContain(node => node.Content == "Name: Ada");
    }

    [Fact]
    public async Task Image_SendsItsSourceAndOnlyTheSizesThatAreSet()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;

        // Act
        var image = host.LastTree.Descendants().First(node => node.Type == "Image");

        // Assert
        image.Attribute("Source").ShouldBe("logo");
        image.Attribute("WidthRequest").ShouldBe("32");
        image.Attributes.ShouldNotContainKey("HeightRequest");
        image.Attribute("Description").ShouldBe("Logo");
    }

    [Fact]
    public async Task Image_SendsTheIconAndEachPlatformsOwnName()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;

        // Act
        var images = host.LastTree.Descendants().Where(node => node.Type == "Image").ToList();

        // Assert
        images[1].Attribute("Icon").ShouldBe("Heart");
        images[1].Attribute("HeightRequest").ShouldBe("20");
        images[1].Attributes.ShouldNotContainKey("AppleSymbol");
        images[1].Attributes.ShouldNotContainKey("MaterialIcon");
        images[1].Attributes.ShouldNotContainKey("Source");
        images[2].Attribute("Icon").ShouldBe("Run");
        images[2].Attribute("AppleSymbol").ShouldBe("figure.hiking");
        images[2].Attribute("MaterialIcon").ShouldBe("Hiking");
    }

    [Fact]
    public async Task DigitalCrownRotation_SendsItsRangeAndContent()
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;

        // Act
        var crown = host.LastTree.Single("DigitalCrownRotation");

        // Assert
        crown.Attribute("Value").ShouldBe("2.5");
        crown.Attribute("From").ShouldBe("0");
        crown.Attribute("Through").ShouldBe("20");
        crown.Attribute("By").ShouldBe("0.5");
        crown.VisibleChildren.ShouldHaveSingleItem().Content.ShouldBe("Speed: 2.5");
    }

    [Theory]
    [InlineData("3.5", "3.5")]
    [InlineData("1.0E1", "10")]
    [InlineData("25", "20")]
    [InlineData("-1", "0")]
    public async Task DigitalCrownRotation_Changed_UpdatesTheBoundValueWithinTheRange(string turnedTo, string expected)
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var crown = host.LastTree.Single("DigitalCrownRotation");

        // Act
        await app.DispatchEventAsync(crown.Events["changed"], "changed", turnedTo);

        // Assert
        crown.Attribute("Value").ShouldBe(expected);
        host.LastTree.Descendants().ShouldContain(node => node.Content == $"Speed: {expected}");
    }

    [Theory]
    [InlineData("fast")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    public async Task DigitalCrownRotation_ChangedToANonNumber_IsIgnored(string turnedTo)
    {
        // Arrange
        var (app, host) = await StartAsync();
        await using var disposeApp = app;
        var crown = host.LastTree.Single("DigitalCrownRotation");

        // Act
        await app.DispatchEventAsync(crown.Events["changed"], "changed", turnedTo);

        // Assert
        crown.Attribute("Value").ShouldBe("2.5");
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task DigitalCrownRotation_WithAZeroStep_ReportsTheError()
    {
        // Arrange
        var errors = new RecordingErrorHandler();
        var builder = WatchiousApp.CreateBuilder();
        builder.Services.AddSingleton<IWatchiousErrorHandler>(errors);
        await using var app = builder.UseWatchiousApp<ZeroStepCrownPage>().Build();

        // Act
        await app.StartAsync(new RecordingHost());

        // Assert
        errors.Exceptions.ShouldHaveSingleItem().ShouldBeOfType<ArgumentOutOfRangeException>().ParamName.ShouldBe("By");
    }

    [Fact]
    public async Task Controls_StayAsThePageSaysWhenItRefuses()
    {
        // Arrange
        var host = new RecordingHost();
        var app = WatchiousApp.CreateBuilder().UseWatchiousApp<RefusingControlsPage>().Build();
        await using var disposeApp = app;
        await app.StartAsync(host);

        // Act
        await app.DispatchEventAsync(host.LastTree.Single("Picker").Events["selected"], "selected", "2");
        await app.DispatchEventAsync(host.LastTree.Single("DigitalCrownRotation").Events["changed"], "changed", "5");
        await app.DispatchEventAsync(host.LastTree.Single("Slider").Events["changed"], "changed", "2");
        await app.DispatchEventAsync(host.LastTree.Single("Stepper").Events["changed"], "changed", "2");
        await app.DispatchEventAsync(host.LastTree.Single("TextField").Events["changed"], "changed", "new");

        // Assert
        host.LastTree.Descendants().ShouldContain(node => node.Content == "Tries: 5");
        host.LastTree.Single("TextField").Attribute("Text").ShouldBe("old");
        host.LastTree.Single("Picker").Attribute("SelectedIndex").ShouldBe("0");
        host.LastTree.Single("DigitalCrownRotation").Attribute("Value").ShouldBe("1");
        host.LastTree.Single("Slider").Attribute("Value").ShouldBe("1");
        host.LastTree.Single("Stepper").Attribute("Value").ShouldBe("1");
    }

    private static async Task<(WatchiousApp App, RecordingHost Host)> StartAsync()
    {
        var host = new RecordingHost();
        var app = WatchiousApp.CreateBuilder().UseWatchiousApp<ControlsPage>().Build();
        await app.StartAsync(host);
        host.Errors.ShouldBeEmpty();
        return (app, host);
    }
}
