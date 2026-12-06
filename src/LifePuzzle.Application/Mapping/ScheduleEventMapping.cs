using LifePuzzle.Contracts.Schedule;
using LifePuzzle.Domain.Schedule;

namespace LifePuzzle.Application.Mapping;

public static class ScheduleEventMapping
{
    public static ScheduleEventResponse ToResponse(this ScheduleEvent scheduleEvent) =>
        new(
            scheduleEvent.Id,
            scheduleEvent.HouseholdId,
            scheduleEvent.Title,
            scheduleEvent.MemberId,
            scheduleEvent.CreatedByMemberId,
            scheduleEvent.Start,
            scheduleEvent.End,
            scheduleEvent.IsAllDay,
            scheduleEvent.RepeatDays.Select(day => day.ToString()).ToList(),
            scheduleEvent.RepeatUntil,
            scheduleEvent.CreatedAtUtc,
            scheduleEvent.UpdatedAtUtc);

    public static ScheduleOccurrenceResponse ToResponse(this ScheduleOccurrence occurrence) =>
        new(
            occurrence.ScheduleEventId,
            occurrence.Title,
            occurrence.MemberId,
            occurrence.IsAllDay,
            occurrence.Start,
            occurrence.End,
            occurrence.IsRecurring);
}
