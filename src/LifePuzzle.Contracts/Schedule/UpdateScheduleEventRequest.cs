using System.ComponentModel.DataAnnotations;

namespace LifePuzzle.Contracts.Schedule;

/// <summary>
/// Replaces the whole event. <c>Start</c> and <c>End</c> are local wall-clock date-times without an offset
/// (e.g. 2026-12-06T08:00:00); one carrying an offset or "Z" is rejected. No time zone is stored.
/// </summary>
public sealed class UpdateScheduleEventRequest
{
    [Required]
    [MaxLength(200)]
    public string Title { get; init; } = string.Empty;

    /// <summary>The member the event is for; null means the whole household.</summary>
    public Guid? MemberId { get; init; }

    public DateTime Start { get; init; }

    /// <summary>Exclusive end, after <c>Start</c>. For all-day events 00:00 of the day after the last day.</summary>
    public DateTime End { get; init; }

    /// <summary>All-day events start and end at 00:00:00.</summary>
    public bool IsAllDay { get; init; }

    /// <summary>Weekday names ("Monday" … "Sunday") the event repeats on every week; empty or omitted for a one-off.</summary>
    public List<string>? RepeatDays { get; init; }

    /// <summary>Last date (inclusive) of a repeating event; null means no end.</summary>
    public DateOnly? RepeatUntil { get; init; }
}
