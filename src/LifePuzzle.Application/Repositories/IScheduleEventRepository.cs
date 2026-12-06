using LifePuzzle.Domain.Schedule;

namespace LifePuzzle.Application.Repositories;

public interface IScheduleEventRepository
{
    /// <summary>Returns the tracked event only if it belongs to the household.</summary>
    Task<ScheduleEvent?> GetAsync(Guid householdId, Guid scheduleEventId, CancellationToken cancellationToken);

    /// <summary>
    /// The household's events that may have an occurrence overlapping <c>[rangeStart, rangeEnd)</c>, untracked.
    /// With <paramref name="memberIds"/>, only events for those members and household-wide events; empty means all.
    /// Recurring events are returned when they start before the range ends and have not ended before the day
    /// preceding it, so the caller must still expand them (occurrences last at most 24 hours).
    /// </summary>
    Task<IReadOnlyList<ScheduleEvent>> GetCandidatesAsync(
        Guid householdId,
        DateTime rangeStart,
        DateTime rangeEnd,
        IReadOnlyCollection<Guid> memberIds,
        CancellationToken cancellationToken);

    void Add(ScheduleEvent scheduleEvent);

    void Remove(ScheduleEvent scheduleEvent);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
