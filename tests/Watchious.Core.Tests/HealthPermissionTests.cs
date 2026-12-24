using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Enums.Errors;
using Kebechet.Types.Health.Models;
using Shouldly;
using Watchious.Health;
using Xunit;

namespace Watchious.Core.Tests;

public class HealthPermissionTests
{
    private static readonly HealthPermissionDto ReadHeartRate = new() { HealthDataType = HealthDataType.HeartRate, PermissionType = PermissionType.Read };
    private static readonly HealthPermissionDto WriteWorkouts = new() { HealthDataType = HealthDataType.ExerciseSession, PermissionType = PermissionType.Write };

    [Theory]
    [InlineData(HealthPermissionStatus.Granted, true)]
    // HealthKit never tells whether an app may read.
    [InlineData(HealthPermissionStatus.Undisclosed, true)]
    [InlineData(HealthPermissionStatus.Denied, false)]
    [InlineData(HealthPermissionStatus.NotDetermined, false)]
    public async Task RequestPermissions_SucceedsUnlessTheWatchSaysDenied(HealthPermissionStatus status, bool isSuccess)
    {
        // Arrange
        var backend = new FakeHealthBackend { PermissionStatus = status, PermissionAnswer = new PermissionAnswer(true) };
        using var health = HealthTests.CreateHealth(backend);

        // Act
        var result = await health.RequestPermissions([ReadHeartRate], cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBe(isSuccess);
        result.Error.ShouldBe(isSuccess ? null : RequestPermissionError.MissingPermissions);
        result.PermissionStatuses.ShouldHaveSingleItem().Status.ShouldBe(status);
        result.DeniedPermissions.ShouldBe(isSuccess ? [] : [ReadHeartRate]);
        result.IsPermissionScreenShown.ShouldBeTrue();
        result.BackgroundReadStatus.ShouldBeNull();
    }

    [Fact]
    public async Task RequestPermissions_ToReadWorkouts_AsksToSaveThemToo()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        using var health = HealthTests.CreateHealth(backend);

        // Act
        var result = await health.RequestPermissions(
            [WriteWorkouts with { PermissionType = PermissionType.Read }],
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        backend.RequestedPermissions.ShouldBe([WriteWorkouts with { PermissionType = PermissionType.Read }, WriteWorkouts]);
        result.PermissionStatuses.Count.ShouldBe(2);
    }

    [Fact]
    public async Task RequestPermissions_ToWriteWhatThePackageDoesntWrite_ReportsItUnavailable()
    {
        // Arrange
        var backend = new FakeHealthBackend();
        using var health = HealthTests.CreateHealth(backend);

        // Act
        var result = await health.RequestPermissions(
            [ReadHeartRate with { PermissionType = PermissionType.Read | PermissionType.Write }],
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        backend.RequestedPermissions.ShouldBe([ReadHeartRate]);
        result.PermissionStatuses.Select(status => status.Status).ShouldBe([HealthPermissionStatus.Granted, HealthPermissionStatus.Unavailable]);
        result.DeniedPermissions.ShouldBe([ReadHeartRate with { PermissionType = PermissionType.Write }]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RequestPermissions_ForATypeTheWatchDoesntOffer_Throws(bool hasSensors)
    {
        // Arrange
        var backend = new FakeHealthBackend();
        using var health = HealthTests.CreateHealth(hasSensors ? backend : new UnavailableHealthBackend());
        HealthPermissionDto[] permissions = [ReadHeartRate, ReadHeartRate with { HealthDataType = HealthDataType.Weight }];

        // Act
        var request = () => health.RequestPermissions(permissions, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var exception = await request.ShouldThrowAsync<HealthDataTypeNotSupportedException>();
        exception.DataTypes.ShouldBe([HealthDataType.Weight]);
        exception.Platform.ShouldBe(hasSensors ? "Wear OS" : "the desktop preview");
        exception.Message.ShouldContain("Weight");
        backend.RequestedPermissions.ShouldBeEmpty();
    }

    [Fact]
    public async Task RequestPermissions_WithoutHealthSensors_ReportsTheSdkUnavailable()
    {
        // Arrange
        using var health = HealthTests.CreateHealth(new UnavailableHealthBackend());

        // Act
        var result = await health.RequestPermissions([ReadHeartRate], cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        health.IsSupported.ShouldBeFalse();
        result.Error.ShouldBe(RequestPermissionError.SdkUnavailable);
    }

    [Fact]
    public async Task RequestPermissions_InTheBackground_ReportsItsStatus()
    {
        // Arrange
        var backend = new FakeHealthBackend { PermissionAnswer = new PermissionAnswer(true, HealthPermissionStatus.Denied) };
        using var health = HealthTests.CreateHealth(backend);

        // Act
        var result = await health.RequestPermissions([ReadHeartRate], canRequestBackgroundReadPermission: true, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.BackgroundReadStatus.ShouldBe(HealthPermissionStatus.Denied);
    }

    [Fact]
    public async Task RequestPermissions_InTheBackgroundWithoutTheDeclaration_Throws()
    {
        // Arrange
        var backend = new FakeHealthBackend { IsBackgroundReadDeclared = false };
        using var health = HealthTests.CreateHealth(backend);

        // Act
        var request = () => health.RequestPermissions([ReadHeartRate], canRequestBackgroundReadPermission: true, TestContext.Current.CancellationToken);

        // Assert
        await request.ShouldThrowAsync<InvalidOperationException>();
        backend.RequestedPermissions.ShouldBeEmpty();
    }

    [Fact]
    public async Task RequestPermissions_ThatFails_ReportsTheException()
    {
        // Arrange
        var error = new InvalidOperationException("No activity.");
        using var health = HealthTests.CreateHealth(new FakeHealthBackend { PermissionError = error });

        // Act
        var result = await health.RequestPermissions([ReadHeartRate], cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        result.Error.ShouldBe(RequestPermissionError.ProblemWhileGrantingPermissions);
        result.ErrorException.ShouldBe(error);
    }

    [Fact]
    public async Task RequestPermissions_Cancelled_ReportsIt()
    {
        // Arrange
        using var health = HealthTests.CreateHealth(new FakeHealthBackend());

        // Act
        var result = await health.RequestPermissions([ReadHeartRate], cancellationToken: new CancellationToken(true));

        // Assert
        result.Error.ShouldBe(RequestPermissionError.Cancelled);
    }

    [Fact]
    public async Task GetPermissionStatuses_DoesntAskTheUser()
    {
        // Arrange
        var backend = new FakeHealthBackend { PermissionStatus = HealthPermissionStatus.Undisclosed };
        using var health = HealthTests.CreateHealth(backend);
        var weight = ReadHeartRate with { HealthDataType = HealthDataType.Weight };

        // Act
        var statuses = await health.GetPermissionStatuses([ReadHeartRate, weight], TestContext.Current.CancellationToken);

        // Assert
        statuses.ShouldBe(
        [
            new HealthPermissionStatusResult { Permission = ReadHeartRate, Status = HealthPermissionStatus.Undisclosed },
            new HealthPermissionStatusResult { Permission = weight, Status = HealthPermissionStatus.Unavailable },
        ]);
        backend.RequestedPermissions.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetPermissionStatuses_WithoutHealthSensors_AreUnavailable()
    {
        // Arrange
        using var health = HealthTests.CreateHealth(new UnavailableHealthBackend());

        // Act
        var statuses = await health.GetPermissionStatuses([ReadHeartRate], TestContext.Current.CancellationToken);

        // Assert
        statuses.ShouldHaveSingleItem().Status.ShouldBe(HealthPermissionStatus.Unavailable);
    }

    [Fact]
    public void OpenPermissionSettings_TellsWhetherTheWatchHasThem()
    {
        // Arrange
        using var withSettings = HealthTests.CreateHealth(new FakeHealthBackend { OpensPermissionSettings = () => true });
        using var withoutSettings = HealthTests.CreateHealth(new FakeHealthBackend { OpensPermissionSettings = () => false });
        using var failing = HealthTests.CreateHealth(new FakeHealthBackend { OpensPermissionSettings = () => throw new InvalidOperationException() });

        // Act
        var opened = withSettings.OpenPermissionSettings();
        var missing = withoutSettings.OpenPermissionSettings();
        var failed = failing.OpenPermissionSettings();

        // Assert
        opened.IsSuccess.ShouldBeTrue();
        missing.Error.ShouldBe(OpenPermissionSettingsError.NotSupported);
        failed.Error.ShouldBe(OpenPermissionSettingsError.UnexpectedException);
        failed.ErrorException.ShouldBeOfType<InvalidOperationException>();
    }
}
