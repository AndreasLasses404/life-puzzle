using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.Months;
using Microsoft.EntityFrameworkCore;

namespace LifePuzzle.Infrastructure.Persistence.Repositories;

public sealed class MonthRepository(AppDbContext dbContext) : IMonthRepository
{
    public Task<Month?> GetAsync(Guid householdId, Guid monthId, CancellationToken cancellationToken) =>
        dbContext.Months.SingleOrDefaultAsync(m => m.HouseholdId == householdId && m.Id == monthId, cancellationToken);

    public Task<bool> ExistsAsync(Guid householdId, int year, int monthNumber, CancellationToken cancellationToken) =>
        dbContext.Months.AnyAsync(
            m => m.HouseholdId == householdId && m.Year == year && m.MonthNumber == monthNumber,
            cancellationToken);

    public Task<Month?> GetLatestAsync(Guid householdId, CancellationToken cancellationToken) =>
        dbContext.Months.AsNoTracking()
            .Where(m => m.HouseholdId == householdId)
            .OrderByDescending(m => m.Year)
            .ThenByDescending(m => m.MonthNumber)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<(IReadOnlyList<Month> Items, int TotalCount)> GetPagedAsync(Guid householdId, int skip, int take, CancellationToken cancellationToken)
    {
        var query = dbContext.Months.AsNoTracking()
            .Where(m => m.HouseholdId == householdId)
            .OrderByDescending(m => m.Year)
            .ThenByDescending(m => m.MonthNumber);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.Skip(skip).Take(take).ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public void Add(Month month) => dbContext.Months.Add(month);

    public void Remove(Month month) => dbContext.Months.Remove(month);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);
}
