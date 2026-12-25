using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Essentials;
using Watchious.Hosts.watchOS.Essentials;
using Watchious.Hosts.WearOS.Essentials;
using Watchious.Preview;
using Xunit;
using Status = Watchious.Essentials.PermissionStatus;

namespace Watchious.Core.Tests;

public class PermissionTests
{
    // MAUI's names and numbers: an app may store them.
    [Fact]
    public void Statuses_AreMauis()
    {
        // Act
        var statuses = Enum.GetValues<Status>().Select(status => $"{(int)status} {status}");

        // Assert
        statuses.ShouldBe(["0 Unknown", "1 Denied", "2 Disabled", "3 Granted", "4 Restricted", "5 Limited"]);
    }

    [Theory]
    [InlineData(true, false, Status.Granted)]
    [InlineData(true, true, Status.Granted)]
    [InlineData(false, true, Status.Denied)]
    [InlineData(false, false, Status.Unknown)]
    public void WearOS_TellsARefusalFromAQuestionThatNeverCame(bool isGranted, bool isRefused, Status expected)
    {
        // Act
        var status = WearOSPermissionStatus.Of(isGranted, isRefused);

        // Assert
        status.ShouldBe(expected);
    }

    [Theory]
    [InlineData(new[] { Status.Granted, Status.Granted }, Status.Granted)]
    [InlineData(new[] { Status.Granted, Status.Unknown }, Status.Unknown)]
    [InlineData(new[] { Status.Unknown, Status.Denied, Status.Granted }, Status.Denied)]
    public void WearOS_NeedsAllOfAndroidsPermissions(Status[] statuses, Status expected)
    {
        // Act
        var status = WearOSPermissionStatus.OfAll(statuses);

        // Assert
        status.ShouldBe(expected);
    }

    [Theory]
    [InlineData(true, Status.Granted, Status.Granted, Status.Granted)]
    [InlineData(true, Status.Unknown, Status.Granted, Status.Limited)]
    [InlineData(true, Status.Denied, Status.Granted, Status.Limited)]
    [InlineData(true, Status.Denied, Status.Denied, Status.Denied)]
    [InlineData(true, Status.Unknown, Status.Unknown, Status.Unknown)]
    [InlineData(false, Status.Granted, Status.Granted, Status.Disabled)]
    public void WearOS_LocationIsLimitedWhenItIsApproximate(bool isTurnedOn, Status precise, Status approximate, Status expected)
    {
        // Act
        var status = WearOSPermissionStatus.OfLocation(isTurnedOn, precise, approximate);

        // Assert
        status.ShouldBe(expected);
    }

    [Theory]
    [InlineData(Status.Granted, Status.Granted, Status.Granted)]
    [InlineData(Status.Limited, Status.Granted, Status.Limited)]
    [InlineData(Status.Granted, Status.Unknown, Status.Unknown)]
    [InlineData(Status.Limited, Status.Denied, Status.Denied)]
    [InlineData(Status.Denied, Status.Unknown, Status.Denied)]
    [InlineData(Status.Unknown, Status.Unknown, Status.Unknown)]
    [InlineData(Status.Disabled, Status.Granted, Status.Disabled)]
    public void WearOS_LocationAlwaysNeedsTheOneInUse(Status whenInUse, Status background, Status expected)
    {
        // Act
        var status = WearOSPermissionStatus.OfBackgroundLocation(whenInUse, background);

        // Assert
        status.ShouldBe(expected);
    }

    [Theory]
    [InlineData(0, Status.Unknown, Status.Unknown)]
    [InlineData(1, Status.Restricted, Status.Restricted)]
    [InlineData(2, Status.Denied, Status.Denied)]
    [InlineData(3, Status.Granted, Status.Granted)]
    [InlineData(4, Status.Granted, Status.Unknown)]
    [InlineData(4 | WatchOSPermissionStatus.WasAskedForAlways, Status.Granted, Status.Denied)]
    [InlineData(4 | WatchOSPermissionStatus.LocationIsApproximate, Status.Limited, Status.Unknown)]
    [InlineData(3 | WatchOSPermissionStatus.LocationIsApproximate | WatchOSPermissionStatus.WasAskedForAlways, Status.Limited, Status.Limited)]
    [InlineData(2 | WatchOSPermissionStatus.LocationIsApproximate, Status.Denied, Status.Denied)]
    [InlineData(3 | WatchOSPermissionStatus.LocationIsTurnedOff, Status.Disabled, Status.Disabled)]
    public void WatchOS_Location(int answer, Status whenInUse, Status always)
    {
        // Act
        var statuses = new[] { false, true }.Select(isAlways => WatchOSPermissionStatus.OfLocation(answer, isAlways));

        // Assert
        statuses.ShouldBe([whenInUse, always]);
    }

    // The same numbers mean other things for the notifications.
    [Theory]
    [InlineData(0, Status.Unknown, Status.Unknown)]
    [InlineData(1, Status.Restricted, Status.Denied)]
    [InlineData(2, Status.Denied, Status.Granted)]
    [InlineData(3, Status.Granted, Status.Limited)]
    public void WatchOS_OtherPermissionsAndNotifications(int answer, Status other, Status notifications)
    {
        // Act & Assert
        WatchOSPermissionStatus.Of(answer).ShouldBe(other);
        WatchOSPermissionStatus.OfNotifications(answer).ShouldBe(notifications);
    }

    [Theory]
    [InlineData(Status.Granted)]
    [InlineData(Status.Limited)]
    public async Task Service_AsksOnItsFirstUse(Status answer)
    {
        // Arrange
        var permissions = CreatePermissions(PreviewPlatform.WearOS, answer);

        // Act
        await permissions.EnsureAllowedAsync<Permissions.LocationWhenInUse>("Refused");

        // Assert
        var status = await permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
        status.ShouldBe(answer);
    }

    [Fact]
    public async Task Service_LocationTurnedOff_SaysSo()
    {
        // Arrange
        var permissions = CreatePermissions(PreviewPlatform.WearOS, Status.Disabled);

        // Act
        var ensure = () => permissions.EnsureAllowedAsync<Permissions.LocationWhenInUse>("Refused");

        // Assert
        var exception = await ensure.ShouldThrowAsync<FeatureNotEnabledException>();
        exception.Message.ShouldContain("turned off");
    }

    [Theory]
    [InlineData(Status.Denied)]
    [InlineData(Status.Restricted)]
    public async Task Service_ThrowsWhenItIsNotAllowed(Status answer)
    {
        // Arrange
        var permissions = CreatePermissions(PreviewPlatform.watchOS, answer);

        // Act
        var ensure = () => permissions.EnsureAllowedAsync<Permissions.Motion>("Refused");

        // Assert
        var exception = await ensure.ShouldThrowAsync<PermissionException>();
        exception.Message.ShouldBe("Refused");
    }

    [Fact]
    public async Task Preview_TellsNothingBeforeTheAppAsks()
    {
        // Arrange
        var permissions = CreatePermissions(PreviewPlatform.WearOS, Status.Denied);

        // Act
        var before = await permissions.CheckStatusAsync<Permissions.Microphone>();
        var answer = await permissions.RequestAsync<Permissions.Microphone>();
        var after = await permissions.CheckStatusAsync<Permissions.Microphone>();
        var other = await permissions.CheckStatusAsync<Permissions.Bluetooth>();

        // Assert
        new[] { before, answer, after, other }.ShouldBe([Status.Unknown, Status.Denied, Status.Denied, Status.Unknown]);
    }

    // Wear OS asks a second time, and an app should explain itself before. watchOS asks once.
    [Theory]
    [InlineData(nameof(PreviewPlatform.WearOS), true)]
    [InlineData(nameof(PreviewPlatform.watchOS), false)]
    public async Task Preview_WantsAnExplanationAfterTheFirstRefusal(string platform, bool isExplained)
    {
        // Arrange
        var permissions = CreatePermissions(Enum.Parse<PreviewPlatform>(platform), Status.Denied);

        // Act
        var beforeAsking = permissions.ShouldShowRationale<Permissions.LocationWhenInUse>();
        await permissions.RequestAsync<Permissions.LocationWhenInUse>();
        var afterOne = permissions.ShouldShowRationale<Permissions.LocationWhenInUse>();
        await permissions.RequestAsync<Permissions.LocationWhenInUse>();
        var afterTwo = permissions.ShouldShowRationale<Permissions.LocationWhenInUse>();

        // Assert
        new[] { beforeAsking, afterOne, afterTwo }.ShouldBe([false, isExplained, false]);
    }

    [Fact]
    public async Task Preview_FollowsThePagesAnswer()
    {
        // Arrange
        var watch = new PreviewWatch(PreviewPlatform.watchOS) { Settings = new() { PermissionAnswer = Status.Denied } };
        var permissions = CreatePermissions(watch);
        await permissions.RequestAsync<Permissions.PostNotifications>();

        // Act
        watch.Settings = PreviewSettings.Default;

        // Assert
        var status = await permissions.CheckStatusAsync<Permissions.PostNotifications>();
        status.ShouldBe(Status.Granted);
    }

    [Theory]
    [InlineData("Denied", Status.Denied)]
    [InlineData("Limited", Status.Limited)]
    [InlineData(null, Status.Granted)]
    [InlineData("7", Status.Granted)]
    [InlineData("Maybe", Status.Granted)]
    public void Preview_TakesTheAnswerFromItsAddress(string? answer, Status expected)
    {
        // Act
        var settings = PreviewSettings.Default.With(answer is null ? new Dictionary<string, string>() : new() { ["permissions"] = answer });

        // Assert
        settings.PermissionAnswer.ShouldBe(expected);
    }

    [Fact]
    public void Preview_OpensTheAppsSettingsOnlyOnWearOS()
    {
        // Arrange
        var onWearOS = CreatePreview(new PreviewWatch(PreviewPlatform.WearOS)).GetRequiredService<IAppInfo>();
        var onWatchOS = CreatePreview(new PreviewWatch(PreviewPlatform.watchOS)).GetRequiredService<IAppInfo>();

        // Act & Assert
        Should.NotThrow(onWearOS.ShowSettingsUI);
        Should.Throw<FeatureNotSupportedException>(onWatchOS.ShowSettingsUI);
    }

    private static IPermissions CreatePermissions(PreviewPlatform platform, Status answer)
    {
        return CreatePermissions(new PreviewWatch(platform) { Settings = new() { PermissionAnswer = answer } });
    }

    private static IPermissions CreatePermissions(PreviewWatch watch)
    {
        return CreatePreview(watch).GetRequiredService<IPermissions>();
    }

    private static ServiceProvider CreatePreview(PreviewWatch watch)
    {
        var services = new ServiceCollection();
        PreviewEssentials.AddTo(services, watch);
        services.AddLogging();
        return services.BuildServiceProvider();
    }
}
