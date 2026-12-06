using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.Schedule;
using Microsoft.EntityFrameworkCore;

namespace LifePuzzle.Infrastructure.Persistence.Repositories;

public sealed class ScheduleEventRepository(AppDbContext dbContext) : IScheduleEventRepository
{
    public Task<ScheduleEvent?> GetAsync(Guid householdId, Guid scheduleEventId, CancellationToken cancellationToken) =>
        dbContext.ScheduleEvents.SingleOrDefaultAsync(e => e.HouseholdId == householdId && e.Id == scheduleEventId, cancellationToken);

    public async Task<IReadOnlyList<ScheduleEvent>> GetCandidatesAsync(
        Guid householdId,
        DateTime rangeStart,
        DateTime rangeEnd,
        IReadOnlyCollection<Guid> memberIds,
        CancellationToken cancellationToken)
    {
        // Recurring occurrences last at most 24 hours, so one overlapping the range comes from a series that
        // had not ended before the day preceding it.
        var earliestRepeatUntil = DateOnly.FromDateTime(rangeStart.AddDays(-1));
        var memberIdList = memberIds.ToList();

        var query = dbContext.ScheduleEvents.AsNoTracking()
            .Where(e => e.HouseholdId == householdId && e.Start < rangeEnd)
            .Where(e =>
                (e.RepeatDaysMask == 0 && e.End > rangeStart)
                || (e.RepeatDaysMask != 0 && (e.RepeatUntil == null || e.RepeatUntil >= earliestRepeatUntil)));

        if (memberIdList.Count > 0)
        {
            query = query.Where(e => e.MemberId == null || memberIdList.Contains(e.MemberId.Value));
        }

        return await query.ToListAsync(cancellationToken);
    }

    public void Add(ScheduleEvent scheduleEvent) => dbContext.ScheduleEvents.Add(scheduleEvent);

    public void Remove(ScheduleEvent scheduleEvent) => dbContext.ScheduleEvents.Remove(scheduleEvent);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);
}
