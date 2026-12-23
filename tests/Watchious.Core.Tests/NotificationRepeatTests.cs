using Shouldly;
using Watchious.Essentials;
using Xunit;

namespace Watchious.Core.Tests;

// When repeating notifications come. Bratislava goes to summer time on 2027-03-28 (2:00 becomes 3:00) and back on
// 2027-10-31 (3:00 becomes 2:00).
public sealed class NotificationRepeatTests
{
    private static readonly TimeZoneInfo Bratislava = TimeZoneInfo.FindSystemTimeZoneById("Europe/Bratislava");
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

    [Theory]
    [InlineData("2027-01-10T07:00:00+01:00", "2027-01-10T08:30:00+01:00")]
    [InlineData("2027-01-10T08:30:00+01:00", "2027-01-11T08:30:00+01:00")]
    [InlineData("2027-01-10T23:00:00+01:00", "2027-01-11T08:30:00+01:00")]
    [InlineData("2027-03-27T12:00:00+01:00", "2027-03-28T08:30:00+02:00")]
    [InlineData("2027-10-30T12:00:00+02:00", "2027-10-31T08:30:00+01:00")]
    public void Daily_ComesAtItsTimeOfDay(string now, string expected)
    {
        // Arrange
        var notification = Daily("2027-01-05T08:30:00+01:00");

        // Act
        var next = NotificationRepeats.FindNext(notification, DateTimeOffset.Parse(now), Bratislava);

        // Assert
        next.EqualsExact(DateTimeOffset.Parse(expected)).ShouldBeTrue($"was {next:O}");
    }

    [Fact]
    public void Daily_AtATimeThatSummerTimeSkips_ComesAnHourLaterOnThatDayOnly()
    {
        // Arrange
        var notification = Daily("2027-03-01T02:30:00+01:00");

        // Act
        var skipped = NotificationRepeats.FindNext(notification, DateTimeOffset.Parse("2027-03-27T12:00:00+01:00"), Bratislava);
        var after = NotificationRepeats.FindNext(notification, skipped, Bratislava);

        // Assert
        skipped.EqualsExact(DateTimeOffset.Parse("2027-03-28T03:30:00+02:00")).ShouldBeTrue($"was {skipped:O}");
        after.EqualsExact(DateTimeOffset.Parse("2027-03-29T02:30:00+02:00")).ShouldBeTrue($"was {after:O}");
    }

    [Fact]
    public void Daily_AtATimeThatComesTwice_ComesOnce()
    {
        // Arrange
        var notification = Daily("2027-10-01T02:30:00+02:00");

        // Act
        var first = NotificationRepeats.FindNext(notification, DateTimeOffset.Parse("2027-10-30T12:00:00+02:00"), Bratislava);
        var second = NotificationRepeats.FindNext(notification, first, Bratislava);

        // Assert
        first.Date.ShouldBe(new DateTime(2027, 10, 31));
        second.EqualsExact(DateTimeOffset.Parse("2027-11-01T02:30:00+01:00")).ShouldBeTrue($"was {second:O}");
    }

    [Theory]
    [InlineData("2027-01-05T08:29:00+01:00", "2027-01-05T08:30:00+01:00")]
    [InlineData("2027-01-05T08:30:00+01:00", "2027-01-12T08:30:00+01:00")]
    [InlineData("2027-01-09T08:30:00+01:00", "2027-01-12T08:30:00+01:00")]
    [InlineData("2027-03-24T08:30:00+01:00", "2027-03-30T08:30:00+02:00")]
    public void Weekly_ComesOnItsDayOfTheWeek(string now, string expected)
    {
        // Arrange
        var notification = Daily("2027-01-05T08:30:00+01:00") with { Repeat = NotificationRepeat.Weekly };

        // Act
        var next = NotificationRepeats.FindNext(notification, DateTimeOffset.Parse(now), Bratislava);

        // Assert
        next.EqualsExact(DateTimeOffset.Parse(expected)).ShouldBeTrue($"was {next:O}");
    }

    [Fact]
    public void Daily_InAnotherTimeZone_KeepsItsTimeOfDay()
    {
        // Arrange
        var notification = Daily("2027-01-05T08:30:00+01:00");

        // Act
        var next = NotificationRepeats.FindNext(notification, DateTimeOffset.Parse("2027-01-10T12:00:00-05:00"), NewYork);

        // Assert
        next.EqualsExact(DateTimeOffset.Parse("2027-01-11T08:30:00-05:00")).ShouldBeTrue($"was {next:O}");
    }

    [Theory]
    [InlineData("2027-01-05T10:00:00+01:00", "2027-01-05T10:20:00+01:00")]
    [InlineData("2027-01-05T10:20:00+01:00", "2027-01-05T10:40:00+01:00")]
    [InlineData("2027-01-05T13:05:00+01:00", "2027-01-05T13:20:00+01:00")]
    public void Interval_SkipsTheOnesItMissed(string now, string expected)
    {
        // Arrange
        var notification = new LocalNotification(1, "Drink", NotifyTime: DateTimeOffset.Parse("2027-01-05T10:20:00+01:00"))
        {
            Repeat = NotificationRepeat.Interval,
            RepeatInterval = TimeSpan.FromMinutes(20),
        };

        // Act
        var next = NotificationRepeats.FindNext(notification, DateTimeOffset.Parse(now), Bratislava);

        // Assert
        next.ShouldBe(DateTimeOffset.Parse(expected));
    }

    [Fact]
    public void Start_TakesTheTimeOfDayInTheWatchsTimeZone()
    {
        // Arrange
        var now = DateTimeOffset.Parse("2027-01-10T12:00:00Z");
        var notification = Daily("2027-01-05T07:30:00Z");

        // Act
        var started = NotificationRepeats.Start(notification, now, Bratislava);

        // Assert
        started.NotifyTime.ShouldNotBeNull().EqualsExact(DateTimeOffset.Parse("2027-01-11T08:30:00+01:00")).ShouldBeTrue($"was {started.NotifyTime:O}");
    }

    [Fact]
    public void Start_OfAnInterval_ComesAfterOneIntervalInTheWatchsTimeZone()
    {
        // Arrange
        var now = DateTimeOffset.Parse("2027-01-10T12:00:00Z");
        var notification = new LocalNotification(1, "Drink") { Repeat = NotificationRepeat.Interval, RepeatInterval = TimeSpan.FromHours(2) };

        // Act
        var started = NotificationRepeats.Start(notification, now, Bratislava);

        // Assert
        started.NotifyTime.ShouldNotBeNull().EqualsExact(DateTimeOffset.Parse("2027-01-10T15:00:00+01:00")).ShouldBeTrue($"was {started.NotifyTime:O}");
    }

    [Fact]
    public void Start_OfAScheduleThatCantWork_Throws()
    {
        // Arrange
        var now = DateTimeOffset.UtcNow;
        LocalNotification[] notifications =
        [
            new(1, "No time") { Repeat = NotificationRepeat.Daily },
            new(2, "No interval") { Repeat = NotificationRepeat.Interval },
            new(3, "Too short") { Repeat = NotificationRepeat.Interval, RepeatInterval = TimeSpan.FromSeconds(59) },
            new(4, "Both", NotifyTime: now) { Repeat = NotificationRepeat.Interval, RepeatInterval = TimeSpan.FromHours(1) },
        ];

        // Act
        var starts = notifications.Select(notification => (Action)(() => NotificationRepeats.Start(notification, now, Bratislava)));

        // Assert
        starts.ShouldAllBe(start => Throws(start));
    }

    private static bool Throws(Action action)
    {
        try
        {
            action();
            return false;
        }
        catch (ArgumentException)
        {
            return true;
        }
    }

    private static LocalNotification Daily(string time)
    {
        return new LocalNotification(1, "Tablets", NotifyTime: DateTimeOffset.Parse(time)) { Repeat = NotificationRepeat.Daily };
    }
}
