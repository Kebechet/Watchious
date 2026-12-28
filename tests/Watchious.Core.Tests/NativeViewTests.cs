using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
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

    [Fact]
    public async Task Parts_AreInsideTheView_InTheirOrder()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp(MeterWith(builder =>
        {
            AddMark(builder, 0, 0.2);
            AddMark(builder, 1, 0.8, ThemeColors.Error);
        }));

        // Act
        await app.StartAsync(host);

        // Assert
        var marks = host.LastTree.Single("NativeView").Children;
        marks.Select(mark => mark.Type).ShouldBe(["NativePart", "NativePart"]);
        marks.Select(mark => mark.Attributes["PartName"]).ShouldBe(["Mark", "Mark"]);
        marks.Select(mark => mark.Attributes["Native.Position"]).ShouldBe(["0.2", "0.8"]);
        marks[0].Attributes.Keys.ShouldNotContain("Native.MarkColor");
        marks[1].Attributes["Native.MarkColor"].ShouldBe("Error");
    }

    [Fact]
    public async Task EventOfAPart_RunsItsOwnHandler()
    {
        // Arrange
        var host = new RecordingHost();
        var chosen = new List<string>();
        await using var app = CreateApp(MeterWith(builder =>
        {
            AddMark(builder, 0, 0.2, onChosen: args => chosen.Add($"left {args.Value}"));
            AddMark(builder, 1, 0.8, onChosen: args => chosen.Add($"right {args.Value}"));
        }));
        await app.StartAsync(host);

        // Act
        await app.DispatchEventAsync(host.LastTree.Single("NativeView").Children[1].Events["Native.chosen"], "Native.chosen", "1");

        // Assert
        chosen.ShouldBe(["right 1"]);
        host.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task FillsScreen_IsSent_OnlyWhenTheViewWantsIt()
    {
        // Act
        var small = await SingleControl.RenderAsync(typeof(GoldenNativeView), []);
        var large = await SingleControl.RenderAsync(typeof(GoldenNativeView), new() { ["IsLarge"] = true });

        // Assert
        small.Attributes.Keys.ShouldNotContain("FillsScreen");
        large.Attribute("FillsScreen").ShouldBe("true");
    }

    public static TheoryData<string, object> OwnPlaces => new()
    {
        { "WidthRequest", 80.0 },
        { "HeightRequest", 80.0 },
        { "MinimumWidthRequest", 80.0 },
        { "MinimumHeightRequest", 80.0 },
        { "Margin", new Thickness(4) },
        { "HorizontalOptions", LayoutOptions.Center },
        { "VerticalOptions", LayoutOptions.Start },
    };

    [Theory]
    [MemberData(nameof(OwnPlaces))]
    public async Task FillsScreen_WithAPlaceOfItsOwn_IsNotSent(string name, object value)
    {
        // Act
        var view = await SingleControl.RenderAsync(typeof(GoldenNativeView), new() { ["IsLarge"] = true, [name] = value });

        // Assert
        view.Attribute(name).ShouldNotBeNull();
        view.Attributes.Keys.ShouldNotContain("FillsScreen");
    }

    [Fact]
    public async Task AppTest_FindsAPart_AndRaisesItsEvent()
    {
        // Arrange
        var chosen = new List<string?>();
        await using var watch = await TestWatch.StartAsync(() => CreateApp(MeterWith(builder =>
        {
            AddMark(builder, 0, 0.2, label: "Start");
            AddMark(builder, 1, 0.8, onChosen: args => chosen.Add(args.Value), label: "End");
        })));

        // Act
        await watch.Find<GoldenNativeMark>("End").RaiseNativeEventAsync("chosen", "1");

        // Assert
        chosen.ShouldBe(["1"]);
        watch.Find<GoldenNativeView>("80 %").FindAll<GoldenNativeMark>().Select(mark => mark.Text).ShouldBe(["Start", "End"]);
        watch.FindAll<OtherMark>().ShouldBeEmpty();
        watch.Find<GoldenNativeMark>("End").GetAttribute("Native.Position").ShouldBe("0.8");
    }

    [Fact]
    public async Task AppTest_ThatRaisesAnEventWithoutAHandler_SaysWhichThereAre()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(() => CreateApp(MeterWith(builder => AddMark(builder, 0, 0.2, onChosen: _ => { }, label: "Start"))));
        var mark = watch.Find<GoldenNativeMark>();

        // Act
        var ofTheMark = await Should.ThrowAsync<InvalidOperationException>(() => mark.RaiseNativeEventAsync("moved"));
        var ofTheMeter = await Should.ThrowAsync<InvalidOperationException>(() => watch.Find<GoldenNativeView>().RaiseNativeEventAsync("moved"));

        // Assert
        ofTheMark.Message.ShouldBe("Nothing listens to the event \"moved\" of NativePart \"Start\", only to: chosen.");
        ofTheMeter.Message.ShouldBe("Nothing listens to the event \"moved\" of NativeView \"80 %\".");
    }

    [Theory]
    [InlineData(typeof(NativeView))]
    [InlineData(typeof(NativePart))]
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

    private static RenderFragment MeterWith(RenderFragment marks)
    {
        return builder =>
        {
            builder.OpenComponent<GoldenNativeView>(0);
            builder.AddComponentParameter(1, nameof(GoldenNativeView.Text), "80 %");
            builder.AddComponentParameter(2, nameof(GoldenNativeView.ChildContent), marks);
            builder.CloseComponent();
        };
    }

    private static void AddMark(RenderTreeBuilder builder, int key, double position, Color? color = null, Action<NativeEventArgs>? onChosen = null, string? label = null)
    {
        builder.OpenComponent<GoldenNativeMark>(0);
        builder.SetKey(key);
        builder.AddComponentParameter(1, nameof(GoldenNativeMark.Position), position);
        builder.AddComponentParameter(2, nameof(GoldenNativeMark.MarkColor), color);
        builder.AddComponentParameter(3, nameof(GoldenNativeMark.Label), label);
        if (onChosen is not null)
        {
            builder.AddComponentParameter(4, nameof(GoldenNativeMark.OnChosen), new EventCallback<NativeEventArgs>(null, onChosen));
        }

        builder.CloseComponent();
    }

    private static WatchiousApp CreateApp(RenderFragment content)
    {
        var builder = WatchiousApp.CreateBuilder();
        builder.Services.AddSingleton(content);
        builder.UseWatchiousApp<FragmentPage>();
        return builder.Build();
    }

    private sealed class OtherMark : NativePart
    {
        protected override string PartName => "Other";

        protected override void AddNativeAttributes(NativeViewAttributes attributes)
        {
        }
    }
}
