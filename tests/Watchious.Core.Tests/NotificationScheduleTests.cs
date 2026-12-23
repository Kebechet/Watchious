using Shouldly;
using Watchious.Essentials;
using Xunit;

namespace Watchious.Core.Tests;

// The notifications that wait for their time on Wear OS, across restarts of the app and the watch.
public sealed class NotificationScheduleTests : IDisposable
{
    private static readonly DateTimeOffset Time = new(2026, 12, 23, 18, 0, 0, TimeSpan.FromHours(1));

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "watchious-tests-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_folder, "Watchious", "notifications.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void Add_KeepsTheWholeNotificationAcrossInstances()
    {
        // Arrange
        var notification = new LocalNotification(7, "Tablety – ráno", "Dve \"modré\"", Time) { Route = "/detail/7", DropIfMissed = true, CategoryId = "reminder", Data = new Dictionary<string, string> { ["set"] = "3" } };

        // Act
        new NotificationSchedule(FilePath).Add(notification);

        // Assert
        var loaded = new NotificationSchedule(FilePath).GetAll().ShouldHaveSingleItem();
        loaded.Data.ShouldNotBeNull()["set"].ShouldBe("3");
        loaded.ShouldBe(notification with { Data = loaded.Data });
    }

    [Fact]
    public void Add_WithTheIdOfAnotherOne_ReplacesIt()
    {
        // Arrange
        var schedule = new NotificationSchedule(FilePath);
        schedule.Add(new LocalNotification(1, "First", NotifyTime: Time));
        schedule.Add(new LocalNotification(2, "Second", NotifyTime: Time));

        // Act
        schedule.Add(new LocalNotification(1, "First again", NotifyTime: Time.AddHours(1)));

        // Assert
        schedule.GetAll().Select(notification => notification.Title).ShouldBe(["Second", "First again"]);
    }

    [Fact]
    public void Take_GivesANotificationOnce()
    {
        // Arrange
        var schedule = new NotificationSchedule(FilePath);
        schedule.Add(new LocalNotification(1, "First", NotifyTime: Time));
        schedule.Add(new LocalNotification(2, "Second", NotifyTime: Time));

        // Act
        var taken = schedule.Take(1);
        var takenAgain = schedule.Take(1);

        // Assert
        taken.ShouldNotBeNull().Title.ShouldBe("First");
        takenAgain.ShouldBeNull();
        schedule.GetAll().ShouldHaveSingleItem().Id.ShouldBe(2);
    }

    [Fact]
    public void Take_FromManyThreads_GivesEachNotificationToOne()
    {
        // Arrange
        var schedule = new NotificationSchedule(FilePath);
        foreach (var id in Enumerable.Range(1, 5))
        {
            schedule.Add(new LocalNotification(id, "Notification", NotifyTime: Time));
        }

        // Act
        var taken = Enumerable.Range(0, 40).AsParallel().Select(index => schedule.Take(index % 5 + 1)).Where(notification => notification is not null).ToList();

        // Assert
        taken.Select(notification => notification!.Id).Order().ShouldBe([1, 2, 3, 4, 5]);
    }

    [Fact]
    public void TakeDue_OfARepeatingOne_GivesItOnceAndKeepsItsNextTime()
    {
        // Arrange
        var schedule = new NotificationSchedule(FilePath);
        schedule.Add(new LocalNotification(1, "Tablets", NotifyTime: Time) { Repeat = NotificationRepeat.Daily });

        // Act
        var early = schedule.TakeDue(1, Time.AddMinutes(-1), TimeZoneInfo.Utc);
        var due = schedule.TakeDue(1, Time.AddSeconds(1), TimeZoneInfo.Utc);
        var again = schedule.TakeDue(1, Time.AddSeconds(2), TimeZoneInfo.Utc);

        // Assert
        early.ShouldBeNull();
        due.ShouldNotBeNull().NotifyTime.ShouldBe(Time);
        again.ShouldBeNull();
        schedule.GetAll().ShouldHaveSingleItem().NotifyTime.ShouldNotBeNull().ShouldBeGreaterThan(Time.AddSeconds(2));
    }

    [Fact]
    public void TakeDue_OfOneThatDoesntRepeat_RemovesIt()
    {
        // Arrange
        var schedule = new NotificationSchedule(FilePath);
        schedule.Add(new LocalNotification(1, "Tablets", NotifyTime: Time));

        // Act
        var due = schedule.TakeDue(1, Time.AddSeconds(1), TimeZoneInfo.Utc);

        // Assert
        due.ShouldNotBeNull();
        schedule.GetAll().ShouldBeEmpty();
    }

    [Fact]
    public void MoveRepeats_KeepsTheTimeOfDayOfRepeatingOnesOnly()
    {
        // Arrange
        var newYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var schedule = new NotificationSchedule(FilePath);
        schedule.Add(new LocalNotification(1, "Tablets", NotifyTime: Time) { Repeat = NotificationRepeat.Daily });
        schedule.Add(new LocalNotification(2, "Flight", NotifyTime: Time));
        schedule.Add(new LocalNotification(3, "Drink", NotifyTime: Time) { Repeat = NotificationRepeat.Interval, RepeatInterval = TimeSpan.FromHours(1) });

        // Act
        schedule.MoveRepeats(Time.AddHours(-3), newYork);

        // Assert
        schedule.GetAll().Select(notification => notification.NotifyTime).ShouldBe([new DateTimeOffset(2026, 12, 23, 18, 0, 0, TimeSpan.FromHours(-5)), Time, Time]);
    }

    [Fact]
    public void TakeAll_EmptiesTheSchedule()
    {
        // Arrange
        var schedule = new NotificationSchedule(FilePath);
        schedule.Add(new LocalNotification(1, "First", NotifyTime: Time));
        schedule.Add(new LocalNotification(2, "Second", NotifyTime: Time));

        // Act
        var taken = schedule.TakeAll();

        // Assert
        taken.Count.ShouldBe(2);
        schedule.GetAll().ShouldBeEmpty();
        new NotificationSchedule(FilePath).GetAll().ShouldBeEmpty();
    }

    [Fact]
    public void CorruptFile_CountsAsEmptyAndIsReplaced()
    {
        // Arrange
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, "[{\"Id\":1,\"Tit");
        var schedule = new NotificationSchedule(FilePath);
        var before = schedule.GetAll();

        // Act
        schedule.Add(new LocalNotification(2, "Second", NotifyTime: Time));

        // Assert
        before.ShouldBeEmpty();
        schedule.GetAll().ShouldHaveSingleItem().Id.ShouldBe(2);
    }

    // What an earlier version of the app wrote, before a property it didn't know.
    [Fact]
    public void FileOfAnOlderVersion_GetsTheDefaults()
    {
        // Arrange
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, """[{"Id":1,"Title":"First","NotifyTime":"2026-12-23T18:00:00+01:00"}]""");

        // Act
        var notification = new NotificationSchedule(FilePath).GetAll().ShouldHaveSingleItem();

        // Assert
        notification.ShouldBe(new LocalNotification(1, "First", NotifyTime: Time));
    }
}
