using LifePuzzle.Domain.Schedule;

namespace LifePuzzle.UnitTests.Domain;

public class ScheduleOccurrenceExpanderTests
{
    private static readonly Guid HouseholdId = Guid.NewGuid();

    private static ScheduleEvent OneOff(DateTime start, DateTime end, bool isAllDay = false) =>
        ScheduleEvent.Create(HouseholdId, "One-off", null, null, start, end, isAllDay, [], null);

    private static ScheduleEvent Weekly(DateTime start, DateTime end, DayOfWeek[] days, DateOnly? until = null) =>
        ScheduleEvent.Create(HouseholdId, "Weekly", null, null, start, end, false, days, until);

    private static IReadOnlyList<ScheduleOccurrence> Expand(ScheduleEvent scheduleEvent, DateOnly from, DateOnly to) =>
        ScheduleOccurrenceExpander.Expand(scheduleEvent, from.ToDateTime(TimeOnly.MinValue), to.AddDays(1).ToDateTime(TimeOnly.MinValue));

    [Fact]
    public void OneOff_InsideTheRange_AppearsOnce()
    {
        var scheduleEvent = OneOff(new DateTime(2026, 12, 10, 14, 0, 0), new DateTime(2026, 12, 10, 15, 0, 0));

        var occurrences = Expand(scheduleEvent, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));

        var occurrence = Assert.Single(occurrences);
        Assert.Equal(new DateTime(2026, 12, 10, 14, 0, 0), occurrence.Start);
        Assert.Equal(new DateTime(2026, 12, 10, 15, 0, 0), occurrence.End);
        Assert.False(occurrence.IsRecurring);
        Assert.Equal(scheduleEvent.Id, occurrence.ScheduleEventId);
    }

    [Fact]
    public void OneOff_OutsideTheRange_IsLeftOut()
    {
        var scheduleEvent = OneOff(new DateTime(2026, 11, 30, 14, 0, 0), new DateTime(2026, 11, 30, 15, 0, 0));

        Assert.Empty(Expand(scheduleEvent, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)));
    }

    [Fact]
    public void OneOff_StartingBeforeFromButOverlapping_IsIncluded()
    {
        var scheduleEvent = OneOff(new DateTime(2026, 11, 29, 12, 0, 0), new DateTime(2026, 12, 2, 12, 0, 0));

        var occurrence = Assert.Single(Expand(scheduleEvent, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)));

        Assert.Equal(new DateTime(2026, 11, 29, 12, 0, 0), occurrence.Start);
    }

    [Fact]
    public void OneOff_EndingExactlyAtFrom_IsLeftOut()
    {
        var scheduleEvent = OneOff(new DateTime(2026, 11, 30, 22, 0, 0), new DateTime(2026, 12, 1, 0, 0, 0));

        Assert.Empty(Expand(scheduleEvent, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)));
    }

    [Fact]
    public void OneOff_StartingExactlyAtTheDayAfterTo_IsLeftOut()
    {
        var scheduleEvent = OneOff(new DateTime(2027, 1, 1, 0, 0, 0), new DateTime(2027, 1, 1, 1, 0, 0));

        Assert.Empty(Expand(scheduleEvent, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)));
    }

    [Fact]
    public void AllDay_AppearsOnlyOnItsDay()
    {
        var scheduleEvent = OneOff(new DateTime(2026, 12, 6), new DateTime(2026, 12, 7), isAllDay: true);

        var onTheDay = Assert.Single(Expand(scheduleEvent, new DateOnly(2026, 12, 6), new DateOnly(2026, 12, 6)));

        Assert.True(onTheDay.IsAllDay);
        Assert.Empty(Expand(scheduleEvent, new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 7)));
        Assert.Empty(Expand(scheduleEvent, new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 5)));
    }

    [Fact]
    public void Weekly_WithSeveralWeekdays_AppearsOnEachMatchingDate()
    {
        // Monday 2026-12-07 08:00-09:00, repeating Monday, Wednesday, Friday.
        var scheduleEvent = Weekly(
            new DateTime(2026, 12, 7, 8, 0, 0),
            new DateTime(2026, 12, 7, 9, 0, 0),
            [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday]);

        var occurrences = Expand(scheduleEvent, new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 20));

        Assert.Equal(
            [
                new DateTime(2026, 12, 7, 8, 0, 0),
                new DateTime(2026, 12, 9, 8, 0, 0),
                new DateTime(2026, 12, 11, 8, 0, 0),
                new DateTime(2026, 12, 14, 8, 0, 0),
                new DateTime(2026, 12, 16, 8, 0, 0),
                new DateTime(2026, 12, 18, 8, 0, 0),
            ],
            occurrences.Select(o => o.Start));
        Assert.All(occurrences, o => Assert.Equal(TimeSpan.FromHours(1), o.End - o.Start));
        Assert.All(occurrences, o => Assert.True(o.IsRecurring));
    }

    [Fact]
    public void Weekly_DoesNotAppearBeforeItsStartDate()
    {
        var scheduleEvent = Weekly(
            new DateTime(2026, 12, 14, 8, 0, 0),
            new DateTime(2026, 12, 14, 9, 0, 0),
            [DayOfWeek.Monday]);

        var occurrences = Expand(scheduleEvent, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 21));

        Assert.Equal(
            [new DateTime(2026, 12, 14, 8, 0, 0), new DateTime(2026, 12, 21, 8, 0, 0)],
            occurrences.Select(o => o.Start));
    }

    [Fact]
    public void Weekly_RepeatUntil_IsInclusiveAndStopsAfterIt()
    {
        var scheduleEvent = Weekly(
            new DateTime(2026, 12, 7, 8, 0, 0),
            new DateTime(2026, 12, 7, 9, 0, 0),
            [DayOfWeek.Monday],
            until: new DateOnly(2026, 12, 21));

        var occurrences = Expand(scheduleEvent, new DateOnly(2026, 12, 1), new DateOnly(2027, 1, 31));

        Assert.Equal(
            [new DateTime(2026, 12, 7, 8, 0, 0), new DateTime(2026, 12, 14, 8, 0, 0), new DateTime(2026, 12, 21, 8, 0, 0)],
            occurrences.Select(o => o.Start));
    }

    [Fact]
    public void Weekly_OccurrenceStartedBeforeFromButOverlappingIt_IsIncluded()
    {
        // Sundays 22:00 to 02:00 the next day.
        var scheduleEvent = Weekly(
            new DateTime(2026, 12, 6, 22, 0, 0),
            new DateTime(2026, 12, 7, 2, 0, 0),
            [DayOfWeek.Sunday]);

        var occurrence = Assert.Single(Expand(scheduleEvent, new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 14)));

        Assert.Equal(new DateTime(2026, 12, 13, 22, 0, 0), occurrence.Start);
        Assert.Equal(new DateTime(2026, 12, 14, 2, 0, 0), occurrence.End);
    }

    [Fact]
    public void Weekly_OccurrenceEndingExactlyAtFrom_IsLeftOut()
    {
        var scheduleEvent = Weekly(
            new DateTime(2026, 12, 6, 22, 0, 0),
            new DateTime(2026, 12, 7, 0, 0, 0),
            [DayOfWeek.Sunday]);

        Assert.Empty(Expand(scheduleEvent, new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 14)));
    }

    [Fact]
    public void Weekly_24HourOccurrence_FromTheDayBeforeFromEndsAtFrom_IsLeftOut()
    {
        var scheduleEvent = Weekly(
            new DateTime(2026, 12, 6, 0, 0, 0),
            new DateTime(2026, 12, 7, 0, 0, 0),
            [DayOfWeek.Sunday]);

        Assert.Empty(Expand(scheduleEvent, new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 14)));
        Assert.Single(Expand(scheduleEvent, new DateOnly(2026, 12, 13), new DateOnly(2026, 12, 13)));
    }

    [Fact]
    public void Weekly_RepeatUntilBeforeTheRange_ReturnsNothing()
    {
        var scheduleEvent = Weekly(
            new DateTime(2026, 11, 2, 8, 0, 0),
            new DateTime(2026, 11, 2, 9, 0, 0),
            [DayOfWeek.Monday],
            until: new DateOnly(2026, 11, 30));

        Assert.Empty(Expand(scheduleEvent, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)));
    }

    [Fact]
    public void Weekly_KeepsTheWallClockTimeAcrossADaylightSavingChange()
    {
        // Sundays at 08:00; the clocks change in Europe on 2027-03-28 and in the US on 2027-03-14.
        var scheduleEvent = Weekly(
            new DateTime(2027, 3, 7, 8, 0, 0),
            new DateTime(2027, 3, 7, 9, 30, 0),
            [DayOfWeek.Sunday]);

        var occurrences = Expand(scheduleEvent, new DateOnly(2027, 3, 1), new DateOnly(2027, 4, 5));

        Assert.Equal(5, occurrences.Count);
        Assert.All(occurrences, o => Assert.Equal(new TimeSpan(8, 0, 0), o.Start.TimeOfDay));
        Assert.All(occurrences, o => Assert.Equal(new TimeSpan(9, 30, 0), o.End.TimeOfDay));
    }
}
