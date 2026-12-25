using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

public class TextInputTests
{
    [Theory]
    [InlineData(typeof(TextField))]
    [InlineData(typeof(Editor))]
    public async Task Input_ByDefault_SendsOnlyItsText(Type type)
    {
        // Act
        var input = await SingleControl.RenderAsync(type, []);

        // Assert
        input.Attribute("Text").ShouldBe("");
        foreach (var name in new[] { "Placeholder", "Keyboard", "MaxLength", "IsReadOnly", "IsPassword", "UseSystemInput" })
        {
            input.Attributes.ShouldNotContainKey(name);
        }
        input.Events.ShouldNotContainKey("completed");
    }

    [Theory]
    [InlineData(typeof(TextField))]
    [InlineData(typeof(Editor))]
    public async Task Input_SendsWhatTheKeyboardNeeds(Type type)
    {
        // Act
        var input = await SingleControl.RenderAsync(type, new()
        {
            [nameof(TextInput.Keyboard)] = Keyboard.Email,
            [nameof(TextInput.MaxLength)] = 20,
            [nameof(TextInput.IsReadOnly)] = true,
        });

        // Assert
        input.Attribute("Keyboard").ShouldBe("Email");
        input.Attribute("MaxLength").ShouldBe("20");
        input.Attribute("IsReadOnly").ShouldBe("true");
    }

    [Theory]
    [InlineData(typeof(TextField))]
    [InlineData(typeof(Editor))]
    public async Task Completed_ComesWithTheNewTextBound(Type type)
    {
        // Arrange
        var text = "";
        string? completed = null;
        var receiver = new object();
        var (app, host) = await StartAsync(builder =>
        {
            builder.OpenComponent(0, type);
            builder.AddComponentParameter(1, nameof(TextInput.Text), text);
            builder.AddComponentParameter(2, nameof(TextInput.TextChanged), EventCallback.Factory.Create<string>(receiver, value => text = value));
            builder.AddComponentParameter(3, nameof(TextInput.Completed), EventCallback.Factory.Create(receiver, () => completed = text));
            builder.CloseComponent();
        });
        await using var disposeApp = app;
        var events = host.LastTree.Single(type.Name).Events;

        // Act
        await app.DispatchEventAsync(events["changed"], "changed", "Milk");
        await app.DispatchEventAsync(events["completed"], "completed", null);

        // Assert
        completed.ShouldBe("Milk");
    }

    // A text the page sets isn't the user's.
    [Fact]
    public async Task LongerText_OfThePage_IsShownWhole()
    {
        // Act
        var input = await SingleControl.RenderAsync(typeof(TextField), new()
        {
            [nameof(TextInput.Text)] = "Morning run",
            [nameof(TextInput.MaxLength)] = 5,
        });

        // Assert
        input.Attribute("Text").ShouldBe("Morning run");
    }

    [Fact]
    public async Task NegativeMaxLength_IsAnError()
    {
        // Arrange
        var errors = new RecordingErrorHandler();
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<FragmentPage>();
        builder.Services.AddSingleton<IWatchiousErrorHandler>(errors);
        builder.Services.AddSingleton<RenderFragment>(content =>
        {
            content.OpenComponent<TextField>(0);
            content.AddComponentParameter(1, nameof(TextInput.MaxLength), -1);
            content.CloseComponent();
        });
        await using var app = builder.Build();

        // Act
        await app.StartAsync(new RecordingHost());

        // Assert
        errors.Exceptions.ShouldHaveSingleItem().ShouldBeOfType<ArgumentOutOfRangeException>().ParamName.ShouldBe(nameof(TextInput.MaxLength));
    }

    // The system's input would show it.
    [Fact]
    public async Task Password_IsNotWrittenInTheSystemsInput()
    {
        // Act
        var input = await SingleControl.RenderAsync(typeof(TextField), new()
        {
            [nameof(TextField.IsPassword)] = true,
            [nameof(TextField.UseSystemInput)] = true,
        });

        // Assert
        input.Attribute("IsPassword").ShouldBe("true");
        input.Attributes.ShouldNotContainKey("UseSystemInput");
    }

    private static async Task<(WatchiousApp App, RecordingHost Host)> StartAsync(RenderFragment content)
    {
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<FragmentPage>();
        builder.Services.AddSingleton(content);
        var app = builder.Build();
        var host = new RecordingHost();
        await app.StartAsync(host);
        return (app, host);
    }
}
