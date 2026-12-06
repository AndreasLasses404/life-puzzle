namespace LifePuzzle.Domain.Schedule;

/// <summary>
/// Turns a schedule event into the occurrences overlapping a wall-clock range. Pure date-time arithmetic without
/// time zones, so a weekly 08:00 event stays at 08:00 on both sides of a daylight-saving change.
/// </summary>
public static class ScheduleOccurrenceExpander
{
    /// <summary>The occurrences of <paramref name="scheduleEvent"/> with <c>start &lt; rangeEnd &amp;&amp; end &gt; rangeStart</c>, by start.</summary>
    public static IReadOnlyList<ScheduleOccurrence> Expand(ScheduleEvent scheduleEvent, DateTime rangeStart, DateTime rangeEnd)
    {
        var duration = scheduleEvent.End - scheduleEvent.Start;
        var occurrences = new List<ScheduleOccurrence>();

        if (!scheduleEvent.IsRecurring)
        {
            if (Overlaps(scheduleEvent.Start, scheduleEvent.End, rangeStart, rangeEnd))
            {
                occurrences.Add(ToOccurrence(scheduleEvent, scheduleEvent.Start, scheduleEvent.End));
            }

            return occurrences;
        }

        // An occurrence lasts at most 24 hours, so one that overlaps the range starts at the latest the day before it.
        var firstDate = scheduleEvent.Start.Date;
        var dayBeforeRange = rangeStart.Date.AddDays(-1);
        if (dayBeforeRange > firstDate)
        {
            firstDate = dayBeforeRange;
        }

        var lastDate = rangeEnd.Date;
        if (scheduleEvent.RepeatUntil is { } until && until.ToDateTime(TimeOnly.MinValue) < lastDate)
        {
            lastDate = until.ToDateTime(TimeOnly.MinValue);
        }

        for (var date = firstDate; date <= lastDate; date = date.AddDays(1))
        {
            if (!Weekdays.Contains(scheduleEvent.RepeatDaysMask, date.DayOfWeek))
            {
                continue;
            }

            var start = date + scheduleEvent.Start.TimeOfDay;
            var end = start + duration;
            if (Overlaps(start, end, rangeStart, rangeEnd))
            {
                occurrences.Add(ToOccurrence(scheduleEvent, start, end));
            }
        }

        return occurrences;
    }

    private static bool Overlaps(DateTime start, DateTime end, DateTime rangeStart, DateTime rangeEnd) =>
        start < rangeEnd && end > rangeStart;

    private static ScheduleOccurrence ToOccurrence(ScheduleEvent scheduleEvent, DateTime start, DateTime end) =>
        new(
            scheduleEvent.Id,
            scheduleEvent.Title,
            scheduleEvent.MemberId,
            scheduleEvent.IsAllDay,
            start,
            end,
            scheduleEvent.IsRecurring);
}
