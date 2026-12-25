using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

public class NativeViewTests
{
    [Fact]
    public async Task Attributes_AreSentAsTextInEveryLanguage()
    {
        // Arrange
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("sk-SK");
        try
        {
            // Act
            var view = await SingleControl.RenderAsync(typeof(GoldenNativeView), new()
            {
                ["Text"] = "142 bpm",
                ["Level"] = 0.5,
                ["IsBold"] = true,
                ["BarColor"] = ThemeColors.Primary,
            });

            // Assert
            view.Type.ShouldBe("NativeView");
            view.Attribute("ViewName").ShouldBe("Meter");
            view.Attribute("Native.Text").ShouldBe("142 bpm");
            view.Attribute("Native.Level").ShouldBe("0.5");
            view.Attribute("Native.IsBold").ShouldBe("true");
            view.Attribute("Native.BarColor").ShouldBe("Primary");
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public async Task AttributeWithoutAValue_AndEventWithoutAHandler_AreNotSent()
    {
        // Act
        var view = await SingleControl.RenderAsync(typeof(GoldenNativeView), []);

        // Assert
        view.Attributes.Keys.ShouldNotContain("Native.Text");
        view.Attributes.Keys.ShouldNotContain("Native.BarColor");
        view.Attribute("Native.IsBold").ShouldBe("false");
        view.Events.ShouldBeEmpty();
    }

    [Fact]
    public async Task PropertiesOfEveryControl_AreSentToo()
    {
        // Act
        var view = await SingleControl.RenderAsync(typeof(GoldenNativeView), new() { ["HeightRequest"] = 80.0, ["Description"] = "Heart rate" });

        // Assert
        view.Attribute("HeightRequest").ShouldBe("80");
        view.Attribute("Description").ShouldBe("Heart rate");
    }

    [Fact]
    public async Task Event_RunsItsHandler_AndThePageDrawsAgain()
    {
        // Arrange
        var host = new RecordingHost();
        var level = 1.0;
        await using var app = CreateApp(builder =>
        {
            builder.OpenComponent<GoldenNativeView>(0);
            builder.AddComponentParameter(1, nameof(GoldenNativeView.Level), level);
            builder.AddComponentParameter(2, nameof(GoldenNativeView.OnChanged), new EventCallback<NativeEventArgs>(null, (NativeEventArgs args) => level = double.Parse(args.Value!, CultureInfo.InvariantCulture)));
            builder.CloseComponent();
        });
        await app.StartAsync(host);

        // Act
        await app.DispatchEventAsync(host.LastTree.Single("NativeView").Events["Native.changed"], "Native.changed", "2.5");

        // Assert
        level.ShouldBe(2.5);
        host.Errors.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(typeof(NativeView))]
    [InlineData(typeof(NativeViewAttributes))]
    public void TheApi_IsExperimental_AndItsCodeIsExplained(Type type)
    {
        // Arrange
        var page = File.ReadAllText(Path.Combine(HostCoverageTests.FindRepositoryRoot(), "docs", "troubleshooting.md"));

        // Act
        var experimental = type.GetCustomAttributes(typeof(ExperimentalAttribute), false).ShouldHaveSingleItem().ShouldBeOfType<ExperimentalAttribute>();

        // Assert
        experimental.UrlFormat.ShouldNotBeNull().ShouldEndWith($"/docs/troubleshooting.md#{experimental.DiagnosticId.ToLowerInvariant()}");
        page.ShouldContain($"### {experimental.DiagnosticId}");
    }

    private static WatchiousApp CreateApp(RenderFragment content)
    {
        var builder = WatchiousApp.CreateBuilder();
        builder.Services.AddSingleton(content);
        builder.UseWatchiousApp<FragmentPage>();
        return builder.Build();
    }
}
