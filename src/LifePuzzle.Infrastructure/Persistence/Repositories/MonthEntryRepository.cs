using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.Entries;
using Microsoft.EntityFrameworkCore;

namespace LifePuzzle.Infrastructure.Persistence.Repositories;

public sealed class MonthEntryRepository(AppDbContext dbContext) : IMonthEntryRepository
{
    public Task<MonthEntry?> GetAsync(Guid monthId, EntryKind kind, Guid entryId, CancellationToken cancellationToken) =>
        dbContext.MonthEntries.SingleOrDefaultAsync(
            e => e.MonthId == monthId && e.Kind == kind && e.Id == entryId,
            cancellationToken);

    public async Task<(IReadOnlyList<MonthEntry> Items, int TotalCount)> GetPagedAsync(Guid monthId, EntryKind kind, int skip, int take, CancellationToken cancellationToken)
    {
        var query = dbContext.MonthEntries.AsNoTracking()
            .Where(e => e.MonthId == monthId && e.Kind == kind)
            .OrderBy(e => e.CreatedAtUtc)
            .ThenBy(e => e.Id);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.Skip(skip).Take(take).ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<MonthEntry>> GetByMonthAsync(Guid monthId, CancellationToken cancellationToken) =>
        await dbContext.MonthEntries.AsNoTracking()
            .Where(e => e.MonthId == monthId)
            .OrderBy(e => e.CreatedAtUtc)
            .ThenBy(e => e.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MonthEntry>> GetByMonthsAsync(IReadOnlyCollection<Guid> monthIds, CancellationToken cancellationToken) =>
        await dbContext.MonthEntries.AsNoTracking()
            .Where(e => monthIds.Contains(e.MonthId))
            .OrderBy(e => e.CreatedAtUtc)
            .ThenBy(e => e.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlySet<Guid>> GetMemberIdsWithEntriesAsync(Guid monthId, CancellationToken cancellationToken)
    {
        var ids = await dbContext.MonthEntries.AsNoTracking()
            .Where(e => e.MonthId == monthId)
            .Select(e => e.MemberId)
            .Distinct()
            .ToListAsync(cancellationToken);

        return ids.ToHashSet();
    }

    public void Add(MonthEntry entry) => dbContext.MonthEntries.Add(entry);

    public void Remove(MonthEntry entry) => dbContext.MonthEntries.Remove(entry);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);
}
