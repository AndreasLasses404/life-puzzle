namespace LifePuzzle.Contracts.Schedule;

/// <summary>One showing of a schedule event within the requested range.</summary>
/// <param name="MemberId">The member the event is for; null means the whole household.</param>
/// <param name="Start">Start of this occurrence (local wall-clock, no offset).</param>
/// <param name="End">End of this occurrence (local wall-clock, no offset; exclusive).</param>
/// <param name="IsRecurring">True when the event repeats weekly.</param>
public sealed record ScheduleOccurrenceResponse(
    Guid ScheduleEventId,
    string Title,
    Guid? MemberId,
    bool IsAllDay,
    DateTime Start,
    DateTime End,
    bool IsRecurring);
