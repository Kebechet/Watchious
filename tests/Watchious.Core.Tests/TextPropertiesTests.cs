using Shouldly;
using Watchious.Controls;
using Xunit;

namespace Watchious.Core.Tests;

public class TextPropertiesTests
{
    [Fact]
    public async Task PlainLabel_SendsOnlyItsStyle()
    {
        // Act
        var label = await SingleControl.RenderAsync(typeof(Label), []);

        // Assert
        label.Attributes.Keys.ShouldBe([nameof(Label.Style)]);
    }

    [Theory]
    [InlineData(typeof(Label))]
    [InlineData(typeof(Button))]
    public async Task TextColor_WinsOverTheOneForTheBackground(Type control)
    {
        // Act
        var node = await SingleControl.RenderAsync(control, new() { [nameof(TextControl.TextColor)] = Colors.Red, [nameof(View.BackgroundColor)] = Colors.Gold });

        // Assert
        node.Attribute(nameof(TextControl.TextColor)).ShouldBe("#FF0000FF");
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(28d, "28")]
    [InlineData(12.5, "12.5")]
    [InlineData(0d, null)]
    [InlineData(-3d, null)]
    [InlineData(double.NaN, null)]
    public async Task FontSize_IsSentWhenItMakesSense(double? size, string? expected)
    {
        // Act
        var label = await SingleControl.RenderAsync(typeof(Label), new() { [nameof(Label.FontSize)] = size });

        // Assert
        label.Attributes.GetValueOrDefault(nameof(Label.FontSize)).ShouldBe(expected);
    }

    [Theory]
    [InlineData(FontAttributes.None, null)]
    [InlineData(FontAttributes.Italic, "Italic")]
    [InlineData(FontAttributes.Bold | FontAttributes.Italic, "Bold, Italic")]
    public async Task FontAttributes_AreSentByName(FontAttributes attributes, string? expected)
    {
        // Act
        var label = await SingleControl.RenderAsync(typeof(Label), new() { [nameof(Label.FontAttributes)] = attributes });

        // Assert
        label.Attributes.GetValueOrDefault(nameof(Label.FontAttributes)).ShouldBe(expected);
    }

    [Theory]
    [InlineData(LineBreakMode.WordWrap, 2, "2")]
    [InlineData(LineBreakMode.TailTruncation, 2, "2")]
    [InlineData(LineBreakMode.HeadTruncation, 2, null)]
    [InlineData(LineBreakMode.MiddleTruncation, 2, null)]
    [InlineData(LineBreakMode.WordWrap, 0, null)]
    [InlineData(LineBreakMode.WordWrap, null, null)]
    public async Task MaxLines_IsForModesThatCanHaveMoreThanOneLine(LineBreakMode mode, int? maxLines, string? expected)
    {
        // Act
        var label = await SingleControl.RenderAsync(typeof(Label), new() { [nameof(Label.LineBreakMode)] = mode, [nameof(Label.MaxLines)] = maxLines });

        // Assert
        label.Attributes.GetValueOrDefault(nameof(Label.MaxLines)).ShouldBe(expected);
    }
}
