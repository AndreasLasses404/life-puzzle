namespace LifePuzzle.Domain.Schedule;

/// <summary>One concrete showing of a schedule event: its only one for a one-off, one per matching date for a weekly event.</summary>
public sealed record ScheduleOccurrence(
    Guid ScheduleEventId,
    string Title,
    Guid? MemberId,
    bool IsAllDay,
    DateTime Start,
    DateTime End,
    bool IsRecurring);
