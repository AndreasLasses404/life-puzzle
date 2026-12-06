namespace LifePuzzle.Contracts.Schedule;

/// <param name="MemberId">The member the event is for; null means the whole household.</param>
/// <param name="CreatedByMemberId">The member who created the event; null once that member was deleted.</param>
/// <param name="Start">Local wall-clock date-time without offset.</param>
/// <param name="End">Local wall-clock date-time without offset; exclusive.</param>
/// <param name="RepeatDays">Weekday names the event repeats on; empty for a one-off.</param>
/// <param name="RepeatUntil">Last date (inclusive) of a repeating event; null means no end.</param>
public sealed record ScheduleEventResponse(
    Guid Id,
    Guid HouseholdId,
    string Title,
    Guid? MemberId,
    Guid? CreatedByMemberId,
    DateTime Start,
    DateTime End,
    bool IsAllDay,
    IReadOnlyList<string> RepeatDays,
    DateOnly? RepeatUntil,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
