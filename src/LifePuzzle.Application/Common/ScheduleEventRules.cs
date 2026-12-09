using LifePuzzle.Application.Common.Errors;
using LifePuzzle.Domain.Schedule;

namespace LifePuzzle.Application.Common;

/// <summary>
/// The rules for a schedule event body, shared by create and update. A client can trigger every one of them, so each
/// is a validation error (400) here rather than a <c>DomainException</c> from the entity.
/// </summary>
public static class ScheduleEventRules
{
    /// <summary>The parsed weekdays, or the validation error.</summary>
    public static Result<IReadOnlyList<DayOfWeek>> Validate(
        DateTime start,
        DateTime end,
        bool isAllDay,
        IReadOnlyCollection<string>? repeatDays,
        DateOnly? repeatUntil,
        Guid callerId,
        Guid? requestId)
    {
        if(requestId is not null && requestId != callerId)
        {
            return Fail("A member cannot create a schedule event for other members.");
        }
        
        if (start.Kind != DateTimeKind.Unspecified || end.Kind != DateTimeKind.Unspecified)
        {
            return Fail("Start and end must be local date-times without an offset or 'Z', e.g. 2026-12-06T08:00:00.");
        }

        if (start.Year is < ScheduleEvent.MinYear or > ScheduleEvent.MaxYear
            || end.Year is < ScheduleEvent.MinYear or > ScheduleEvent.MaxYear)
        {
            return Fail($"Start and end must be in the years {ScheduleEvent.MinYear}-{ScheduleEvent.MaxYear}.");
        }

        if (end <= start)
        {
            return Fail("End must be after start.");
        }

        if (isAllDay && (start.TimeOfDay != TimeSpan.Zero || end.TimeOfDay != TimeSpan.Zero))
        {
            return Fail("An all-day event must start and end at 00:00:00.");
        }

        var days = new List<DayOfWeek>();
        foreach (var name in repeatDays ?? [])
        {
            var day = Weekdays.MondayFirst.Cast<DayOfWeek?>().FirstOrDefault(d => d.ToString() == name);
            if (day is null)
            {
                return Fail($"'{name}' is not a weekday; use Monday, Tuesday, Wednesday, Thursday, Friday, Saturday or Sunday.");
            }

            if (days.Contains(day.Value))
            {
                return Fail($"Repeat day '{name}' is listed more than once.");
            }

            days.Add(day.Value);
        }

        if (days.Count == 0)
        {
            return repeatUntil is null
                ? days
                : Fail("Repeat until needs at least one repeat day.");
        }

        if (end - start > ScheduleEvent.MaxRecurringDuration)
        {
            return Fail("A repeating event cannot last longer than 24 hours.");
        }

        if (!days.Contains(start.DayOfWeek))
        {
            return Fail($"Repeat days must include the weekday of the start ({start.DayOfWeek}).");
        }

        if (repeatUntil is { } until)
        {
            if (until.Year is < ScheduleEvent.MinYear or > ScheduleEvent.MaxYear)
            {
                return Fail($"Repeat until must be in the years {ScheduleEvent.MinYear}-{ScheduleEvent.MaxYear}.");
            }

            if (until < DateOnly.FromDateTime(start))
            {
                return Fail("Repeat until cannot be before the start date.");
            }
        }

        return days;
    }

    private static Result<IReadOnlyList<DayOfWeek>> Fail(string reason) =>
        Result.Failure<IReadOnlyList<DayOfWeek>>(ScheduleEventErrors.Invalid(reason));
}
