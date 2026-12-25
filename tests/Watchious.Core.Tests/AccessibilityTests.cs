using Shouldly;
using Watchious.Controls;
using Xunit;

namespace Watchious.Core.Tests;

// What a control tells screen readers and UI tests (View.cs).
public class AccessibilityTests
{
    [Fact]
    public async Task Properties_AreSent()
    {
        // Act
        var button = await SingleControl.RenderAsync(typeof(Button), new()
        {
            [nameof(Button.Text)] = "+",
            [nameof(Button.Description)] = "Add",
            [nameof(Button.Hint)] = "Adds a workout",
            [nameof(Button.IsHeading)] = true,
            [nameof(Button.IsAccessibilityHidden)] = true,
            [nameof(Button.AutomationId)] = "add",
        });

        // Assert
        button.Attribute("Description").ShouldBe("Add");
        button.Attribute("Hint").ShouldBe("Adds a workout");
        button.Attribute("IsHeading").ShouldBe("true");
        button.Attribute("IsAccessibilityHidden").ShouldBe("true");
        button.Attribute("AutomationId").ShouldBe("add");
    }

    [Fact]
    public async Task PropertiesWithoutAValue_AreNotSent()
    {
        // Act
        var button = await SingleControl.RenderAsync(typeof(Button), new()
        {
            [nameof(Button.Text)] = "Add",
            [nameof(Button.Description)] = "",
            [nameof(Button.Hint)] = "",
            [nameof(Button.IsHeading)] = false,
            [nameof(Button.AutomationId)] = "",
        });

        // Assert
        button.Attributes.Keys.ShouldBe(["Text"]);
    }

    [Theory]
    [InlineData(TextStyle.LargeTitle, null, true)]
    [InlineData(TextStyle.Title, null, true)]
    [InlineData(TextStyle.Title, false, false)]
    [InlineData(TextStyle.Headline, null, false)]
    [InlineData(TextStyle.Body, null, false)]
    [InlineData(TextStyle.Body, true, true)]
    public async Task Label_WithATitlesStyle_IsAHeading(TextStyle style, bool? isHeading, bool isSentAsOne)
    {
        // Act
        var label = await SingleControl.RenderAsync(typeof(Label), new()
        {
            [nameof(Label.Style)] = style,
            [nameof(Label.IsHeading)] = isHeading,
        });

        // Assert
        label.Attributes.ContainsKey("IsHeading").ShouldBe(isSentAsOne);
    }
}
