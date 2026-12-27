using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

public class ChoiceTests
{
    [Fact]
    public async Task CheckBox_ThatIsTapped_ChangesItsValue()
    {
        // Arrange
        await using var watch = await StartAsync();
        var monday = watch.Find<CheckBox>("Monday");

        // Act
        await monday.TapAsync();
        var isChecked = monday.IsChecked;
        await monday.TapAsync();

        // Assert
        isChecked.ShouldBeTrue();
        monday.IsChecked.ShouldBeFalse();
    }

    [Fact]
    public async Task CheckBox_WithOnClick_HasTwoParts()
    {
        // Arrange
        await using var watch = await StartAsync();
        var alarm = watch.Find<CheckBox>("Alarm");

        // Act
        await alarm.TapAsync();
        var isCheckedByItsText = alarm.IsChecked;
        await alarm.CheckAsync();

        // Assert
        isCheckedByItsText.ShouldBeFalse();
        alarm.IsChecked.ShouldBeTrue();
        watch.Find<Label>("Opened 1").ShouldNotBeNull();
    }

    [Fact]
    public async Task RadioButton_ThatIsTapped_IsTheOnlyChosenOne()
    {
        // Arrange
        await using var watch = await StartAsync();

        // Act
        await watch.Find<RadioButton>("Miles").TapAsync();

        // Assert
        watch.Find<RadioButton>("Miles").IsChecked.ShouldBeTrue();
        watch.Find<RadioButton>("Kilometers").IsChecked.ShouldBeFalse();
        watch.Find<Label>("Miles, changed 1").ShouldNotBeNull();
    }

    [Fact]
    public async Task RadioButton_ThatIsChosenAlready_ChangesNothing()
    {
        // Arrange
        await using var watch = await StartAsync();

        // Act
        await watch.Find<RadioButton>("Kilometers").TapAsync();

        // Assert
        watch.Find<RadioButton>("Kilometers").IsChecked.ShouldBeTrue();
        watch.Find<Label>("Kilometers, changed 0").ShouldNotBeNull();
    }

    [Fact]
    public async Task RadioButton_WithoutAValue_StandsForNull()
    {
        // Arrange
        await using var watch = await StartAsync();
        var none = watch.Find<RadioButton>("None");
        var isChosenAtFirst = none.IsChecked;

        // Act
        await watch.Find<RadioButton>("Two").TapAsync();

        // Assert
        isChosenAtFirst.ShouldBeTrue();
        none.IsChecked.ShouldBeFalse();
        watch.Find<RadioButton>("Two").IsChecked.ShouldBeTrue();
    }

    [Fact]
    public async Task Group_WhosePageRefusesTheChoice_StaysAsItWas()
    {
        // Arrange
        await using var watch = await StartAsync();

        // Act
        await watch.Find<RadioButton>("Refused").TapAsync();

        // Assert
        watch.Find<RadioButton>("Refused").IsChecked.ShouldBeFalse();
        watch.Find<RadioButton>("Kept").IsChecked.ShouldBeTrue();
    }

    [Theory]
    [InlineData(null, """The Value of the RadioButton "Two" is missing, but the SelectedValue of its group is of the type System.Int32.""")]
    [InlineData("2", """The Value of the RadioButton "Two" is of the type System.String, but the SelectedValue of its group is of the type System.Int32.""")]
    public async Task RadioButton_WithAnotherTypeThanItsGroup_SaysSo(string? value, string message)
    {
        // Act
        var error = await ShowAsync(builder =>
        {
            builder.OpenComponent<RadioButtonGroup<int>>(0);
            builder.AddComponentParameter(1, nameof(RadioButtonGroup<int>.ChildContent), (RenderFragment)(content => AddRadioButton(content, value)));
            builder.CloseComponent();
        });

        // Assert
        error.ShouldBeOfType<InvalidOperationException>().Message.ShouldBe(message);
    }

    [Fact]
    public async Task RadioButton_WithoutAGroup_SaysSo()
    {
        // Act
        var error = await ShowAsync(builder => AddRadioButton(builder, 2));

        // Assert
        error.ShouldBeOfType<InvalidOperationException>().Message.ShouldBe("""The RadioButton "Two" is in no RadioButtonGroup.""");
    }

    private static void AddRadioButton(RenderTreeBuilder builder, object? value)
    {
        builder.OpenComponent<RadioButton>(0);
        builder.AddComponentParameter(1, nameof(RadioButton.Text), "Two");
        builder.AddComponentParameter(2, nameof(RadioButton.Value), value);
        builder.CloseComponent();
    }

    // The error that the content's page fails with.
    private static async Task<Exception> ShowAsync(RenderFragment content)
    {
        var errors = new RecordingErrorHandler();
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<FragmentPage>();
        builder.Services.AddSingleton(content);
        builder.Services.AddSingleton<IWatchiousErrorHandler>(errors);
        await using var app = builder.Build();
        await app.StartAsync(new RecordingHost());
        return errors.Exceptions.ShouldHaveSingleItem();
    }

    private static Task<TestWatch> StartAsync()
    {
        return TestWatch.StartAsync(() => WatchiousApp.CreateBuilder().UseWatchiousApp<ChoicesPage>().Build());
    }
}
