using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Essentials;
using Watchious.Hosts.WearOS.Essentials;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

public class HapticsTests
{
    private static readonly HapticFeedback[] All = Enum.GetValues<HapticFeedback>();

    [Fact]
    public void WearOS_NoTwoMeaningsHaveTheSameSteps()
    {
        // Act
        var steps = All.Select(feedback => string.Join(' ', HapticPattern.Of(feedback).Steps));

        // Assert
        steps.ShouldBeUnique();
    }

    // A wearer tells a short from a long pulse, not 100 from 150 ms.
    [Fact]
    public void WearOS_NoTwoMeaningsHaveARhythmThatFeelsTheSame()
    {
        // Act
        var rhythms = All.Select(feedback => FeltRhythm(HapticPattern.Of(feedback).Rhythm)).ToList();

        // Assert
        rhythms.ShouldBeUnique();
        rhythms[(int)HapticFeedback.Click].ShouldBe(".");
        rhythms[(int)HapticFeedback.NavigationLeftTurn].ShouldBe(".-  .-");
        rhythms[(int)HapticFeedback.NavigationRightTurn].ShouldBe("-.  -.");
    }

    [Fact]
    public void WearOS_PausesAreLongEnoughToFeel()
    {
        // Act
        var pauses = All.Select(HapticPattern.Of).SelectMany(pattern => pattern.Steps.Skip(1)).Select(step => step.Delay);

        // Assert
        pauses.ShouldAllBe(pause => pause >= 50);
    }

    [Fact]
    public void WatchOS_PlaysItsOwnHapticForEachMeaning()
    {
        // Arrange
        var source = File.ReadAllText(Path.Combine(HostCoverageTests.FindRepositoryRoot(), "platforms", "watchOS", "Host", "Essentials.swift"));

        // Act
        var played = Regex.Matches(source, @"case (\d+):\s+\.(\w+)").ToDictionary(match => int.Parse(match.Groups[1].Value), match => match.Groups[2].Value);

        // Assert
        foreach (var feedback in All.Where(feedback => feedback != HapticFeedback.Click))
        {
            played[(int)feedback].ShouldBe(feedback.ToString(), StringCompareShould.IgnoreCase);
        }
    }

    [Fact]
    public void Vibrate_WithoutALength_TakesHalfASecond()
    {
        // Arrange
        var vibration = new RecordingVibration();

        // Act
        vibration.Vibrate();

        // Assert
        vibration.Durations.ShouldBe([TimeSpan.FromMilliseconds(500)]);
    }

    [Fact]
    public void Vibrate_KeepsWithinFiveSeconds()
    {
        // Arrange
        var vibration = new RecordingVibration();

        // Act
        vibration.Vibrate(TimeSpan.FromSeconds(-1));
        vibration.Vibrate(TimeSpan.Zero);
        vibration.Vibrate(TimeSpan.FromSeconds(2));
        vibration.Vibrate(TimeSpan.FromMinutes(1));

        // Assert
        vibration.Durations.ShouldBe([TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5)]);
    }

    [Fact]
    public void Vibration_OnAWatchWithoutIt_Throws()
    {
        // Arrange
        using var provider = CreatePreview(PreviewPlatform.watchOS, new RecordingLoggerProvider());
        var vibration = provider.GetRequiredService<IVibration>();

        // Act & Assert
        vibration.IsSupported.ShouldBeFalse();
        Should.Throw<FeatureNotSupportedException>(vibration.Vibrate).Message.ShouldContain(nameof(IHaptics));
        Should.Throw<FeatureNotSupportedException>(() => vibration.Vibrate(TimeSpan.FromSeconds(1)));
        Should.Throw<FeatureNotSupportedException>(vibration.Cancel);
    }

    [Fact]
    public void Preview_LogsHapticsAndVibrations()
    {
        // Arrange
        using var logs = new RecordingLoggerProvider();
        using var provider = CreatePreview(PreviewPlatform.WearOS, logs);

        // Act
        provider.GetRequiredService<IHaptics>().Play(HapticFeedback.NavigationLeftTurn);
        provider.GetRequiredService<IVibration>().Vibrate(TimeSpan.FromSeconds(1));
        provider.GetRequiredService<IVibration>().Cancel();

        // Assert
        logs.Entries.Select(entry => entry.Message).ShouldBe(["Haptic NavigationLeftTurn", "Vibration of 1000 ms", "Vibration cancelled"]);
    }

    private static ServiceProvider CreatePreview(PreviewPlatform platform, RecordingLoggerProvider logs)
    {
        var services = new ServiceCollection();
        PreviewEssentials.AddTo(services, new PreviewWatch(platform));
        services.AddLogging(logging => logging.AddProvider(logs).SetMinimumLevel(LogLevel.Information));
        return services.BuildServiceProvider();
    }

    private static string FeltRhythm(long[] rhythm)
    {
        return string.Concat(rhythm.Skip(1).Select((duration, index) => index % 2 == 0
            ? duration < 90 ? "." : "-"
            : duration < 200 ? "" : "  "));
    }

    private sealed class RecordingVibration : Vibration
    {
        public List<TimeSpan> Durations { get; } = [];

        public override bool IsSupported => true;

        protected override void VibratePlatform(TimeSpan duration)
        {
            Durations.Add(duration);
        }

        protected override void CancelPlatform()
        {
        }
    }
}
