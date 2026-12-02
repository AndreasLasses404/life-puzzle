using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.Households;
using Microsoft.EntityFrameworkCore;

namespace LifePuzzle.Infrastructure.Persistence.Repositories;

public sealed class HouseholdRepository(AppDbContext dbContext) : IHouseholdRepository
{
    public Task<Household?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Households.SingleOrDefaultAsync(h => h.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Households.AnyAsync(h => h.Id == id, cancellationToken);

    public async Task<(IReadOnlyList<Household> Items, int TotalCount)> GetPagedAsync(int skip, int take, CancellationToken cancellationToken)
    {
        var query = dbContext.Households.AsNoTracking().OrderBy(h => h.CreatedAtUtc).ThenBy(h => h.Id);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.Skip(skip).Take(take).ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public void Add(Household household) => dbContext.Households.Add(household);

    public void Remove(Household household) => dbContext.Households.Remove(household);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);
}
