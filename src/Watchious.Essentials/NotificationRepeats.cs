namespace Watchious.Essentials;

// When a repeating notification comes. Daily and weekly ones keep the time of day the user knows, through daylight saving
// and into another time zone, as watchOS's calendar triggers do.
internal static class NotificationRepeats
{
    // watchOS throws for a shorter one.
    private static readonly TimeSpan ShortestInterval = TimeSpan.FromMinutes(1);

    // Checks the notification's schedule and sets NotifyTime to the first time it comes, if it repeats.
    public static LocalNotification Start(LocalNotification notification, DateTimeOffset now, TimeZoneInfo zone)
    {
        switch (notification.Repeat)
        {
            case NotificationRepeat.None:
                return notification;
            case NotificationRepeat.Interval when notification.RepeatInterval is null || notification.RepeatInterval < ShortestInterval:
                throw new ArgumentException("A notification that repeats at an interval needs a RepeatInterval of at least a minute.");
            case NotificationRepeat.Interval when notification.NotifyTime is not null:
                throw new ArgumentException("A notification that repeats at an interval first comes after one interval, so it can't have a NotifyTime.");
            case NotificationRepeat.Interval:
                return notification with { NotifyTime = TimeZoneInfo.ConvertTime(now + notification.RepeatInterval.Value, zone) };
            case var _ when notification.NotifyTime is null:
                throw new ArgumentException("A daily or weekly notification needs a NotifyTime, whose time of day (and day of the week) it repeats at.");
            default:
                var local = notification with { NotifyTime = TimeZoneInfo.ConvertTime(notification.NotifyTime.Value, zone) };
                return local with { NotifyTime = FindNext(local, now, zone) };
        }
    }

    // The first time after now. The notification has been through Start.
    public static DateTimeOffset FindNext(LocalNotification notification, DateTimeOffset now, TimeZoneInfo zone)
    {
        var last = notification.NotifyTime!.Value;
        if (notification.Repeat == NotificationRepeat.Interval)
        {
            var interval = notification.RepeatInterval!.Value;
            return last > now ? last : last + interval * (Math.Floor((now - last) / interval) + 1);
        }

        // Its clock time when it was scheduled, whatever the offset is now.
        var time = last.DateTime.TimeOfDay;
        var day = TimeZoneInfo.ConvertTime(now, zone).Date;
        while (true)
        {
            var isItsDay = notification.Repeat == NotificationRepeat.Daily || day.DayOfWeek == last.DateTime.DayOfWeek;
            var next = ToZone(day + time, zone);
            if (isItsDay && next > now)
            {
                return next;
            }

            day = day.AddDays(1);
        }
    }

    // A time that daylight saving skips moves on by what it skips: 2:30 becomes 3:30.
    private static DateTimeOffset ToZone(DateTime time, TimeZoneInfo zone)
    {
        if (!zone.IsInvalidTime(time))
        {
            return new DateTimeOffset(time, zone.GetUtcOffset(time));
        }

        var offsetBefore = zone.GetUtcOffset(time.AddDays(-1));
        return TimeZoneInfo.ConvertTime(new DateTimeOffset(time, offsetBefore), zone);
    }
}
