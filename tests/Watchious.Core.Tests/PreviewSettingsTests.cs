using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Essentials;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

// The controls beside the preview's and the live host's watch, and the stand-ins that tell the app what they say.
public class PreviewSettingsTests
{
    [Fact]
    public void Page_HasAControlForEverySetting_ThatStartsWithItsDefault()
    {
        // Arrange
        var html = PageResources.Read("live.html") + PageResources.Read("simulation.html");

        // Act
        var values = Regex.Matches(html, """<(input|select)[^>]*data-setting="(\w+)"[^>]*>""")
            .GroupBy(control => control.Groups[2].Value)
            .ToDictionary(controls => controls.Key, controls => ReadValue(html, [.. controls]));

        // Assert
        values.ShouldBe(PreviewSettings.Default.ToValues(), ignoreOrder: true);
    }

    [Fact]
    public void Page_OffersOnlyValuesThatTheSettingsKnow()
    {
        // Arrange
        var html = PageResources.Read("simulation.html");
        var settings = PreviewSettings.Default;

        // Act
        foreach (Match select in Regex.Matches(html, """<select[^>]*data-setting="(\w+)"[^>]*>(.*?)</select>""", RegexOptions.Singleline))
        {
            var name = select.Groups[1].Value;
            foreach (var option in Regex.Matches(select.Groups[2].Value, "<option[^>]*>(\\w+)<").Select(option => option.Groups[1].Value))
            {
                // Assert
                settings.With(new Dictionary<string, string> { [name] = option }).ToValues()[name].ShouldBe(option);
            }
        }
    }

    [Theory]
    [InlineData("battery", "101")]
    [InlineData("battery", "-1")]
    [InlineData("battery", "full")]
    [InlineData("charging", "yes")]
    [InlineData("heat", "7")]
    [InlineData("buttons", "4")]
    [InlineData("app", "")]
    [InlineData("accessibility", "LessMotion")]
    [InlineData("colour", "red")]
    public void WhatASettingCantBe_ChangesNothing(string name, string value)
    {
        // Act
        var settings = PreviewSettings.Default.With(new Dictionary<string, string> { [name] = value });

        // Assert
        settings.ShouldBe(PreviewSettings.Default);
    }

    [Fact]
    public void Battery_FollowsThePage_UntilItIsGone()
    {
        // Arrange
        var watch = new PreviewWatch(PreviewPlatform.watchOS);
        var provider = CreatePreview(watch);
        var battery = provider.GetRequiredService<IBattery>();
        var seen = new List<string>();
        battery.BatteryInfoChanged += (_, e) => seen.Add(FormattableString.Invariant($"{e.ChargeLevel} {e.State} {e.PowerSource}"));
        battery.EnergySaverStatusChanged += (_, e) => seen.Add($"Saver {e.EnergySaverStatus}");

        // Act
        watch.Settings = watch.Settings with { BatteryPercent = 20 };
        watch.Settings = watch.Settings with { IsCharging = true };
        watch.Settings = watch.Settings with { IsPowerSaving = true };
        watch.Settings = watch.Settings with { BatteryPercent = 100 };
        provider.Dispose();
        watch.Settings = PreviewSettings.Default;

        // Assert
        seen.ShouldBe(["0.2 Discharging Battery", "0.2 Charging Wireless", "Saver On", "1 Full Wireless"]);
    }

    [Fact]
    public void Heat_FollowsThePage_UntilItIsGone()
    {
        // Arrange
        var watch = new PreviewWatch(PreviewPlatform.WearOS);
        var provider = CreatePreview(watch);
        var seen = new List<ThermalState>();
        provider.GetRequiredService<IThermalStatus>().StateChanged += (_, e) => seen.Add(e.State);

        // Act
        watch.Settings = watch.Settings with { ThermalState = ThermalState.Serious };
        provider.Dispose();
        watch.Settings = PreviewSettings.Default;

        // Assert
        seen.ShouldBe([ThermalState.Serious]);
    }

    [Theory]
    [InlineData(nameof(PreviewPlatform.WearOS), NetworkAccess.None)]
    [InlineData(nameof(PreviewPlatform.watchOS), NetworkAccess.Internet)]
    public void Offline_IsToldOnlyByAWatchThatTells(string platform, NetworkAccess expected)
    {
        // Arrange
        var watch = new PreviewWatch(Enum.Parse<PreviewPlatform>(platform)) { Settings = new() { IsOnline = false } };
        using var provider = CreatePreview(watch);

        // Act & Assert
        provider.GetRequiredService<IConnectivity>().NetworkAccess.ShouldBe(expected);
    }

    [Theory]
    [InlineData(nameof(PreviewPlatform.WearOS), "Background Active")]
    [InlineData(nameof(PreviewPlatform.watchOS), "Inactive Background Active")]
    public void AppState_FollowsThePage_AndTheWristOnAnAppleWatch(string platform, string expected)
    {
        // Arrange
        var watch = new PreviewWatch(Enum.Parse<PreviewPlatform>(platform));
        var provider = CreatePreview(watch);
        var seen = new List<AppState>();
        provider.GetRequiredService<IAppLifecycle>().StateChanged += (_, e) => seen.Add(e.State);

        // Act
        watch.Settings = watch.Settings with { IsAmbient = true };
        watch.Settings = watch.Settings with { AppState = AppState.Background };
        watch.Settings = PreviewSettings.Default;
        provider.Dispose();
        watch.Settings = watch.Settings with { AppState = AppState.Inactive };

        // Assert
        string.Join(' ', seen).ShouldBe(expected);
    }

    [Fact]
    public async Task OffBodySensor_ReportsTheWristAtOnce_AndEachChange_UntilItStops()
    {
        // Arrange
        var watch = new PreviewWatch(PreviewPlatform.WearOS);
        await using var provider = CreatePreview(watch);
        var sensor = provider.GetRequiredService<IOffBodySensor>();
        var seen = new List<bool>();
        var first = new TaskCompletionSource();
        sensor.ReadingChanged += (_, e) =>
        {
            seen.Add(e.Reading.IsWorn);
            first.TrySetResult();
        };

        // Act
        sensor.Start();
        await first.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        var startAgain = () => sensor.Start();
        startAgain.ShouldThrow<InvalidOperationException>();
        watch.Settings = watch.Settings with { IsWorn = false };
        watch.Settings = watch.Settings with { BatteryPercent = 10 };
        sensor.Stop();
        watch.Settings = watch.Settings with { IsWorn = true };

        // Assert
        seen.ShouldBe([true, false]);
    }

    private static ServiceProvider CreatePreview(PreviewWatch watch)
    {
        var services = new ServiceCollection();
        services.AddSingleton(TestWatchEvents.Unguarded);
        PreviewEssentials.AddTo(services, watch);
        services.AddLogging(logging => logging.ClearProviders());
        return services.BuildServiceProvider();
    }

    private static string ReadValue(string html, Match[] controls)
    {
        if (controls.Length > 1)
        {
            return string.Join(',', controls.Where(IsChecked).Select(control => Regex.Match(control.Value, "value=\"(\\w+)\"").Groups[1].Value));
        }

        var control = controls[0];
        if (control.Groups[1].Value == "select")
        {
            // The routes are the app's, and the first one of them has no value.
            var options = html[control.Index..html.IndexOf("</select>", control.Index, StringComparison.Ordinal)];
            return Regex.Match(options, "<option selected>(\\w+)<").Groups[1].Value;
        }

        return control.Value.Contains("type=\"checkbox\"", StringComparison.Ordinal)
            ? IsChecked(control) ? "true" : "false"
            : Regex.Match(control.Value, "value=\"(\\w+)\"").Groups[1].Value;
    }

    private static bool IsChecked(Match control)
    {
        return control.Value.Contains(" checked", StringComparison.Ordinal);
    }
}
