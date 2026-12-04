using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.Pantry;
using Microsoft.EntityFrameworkCore;

namespace LifePuzzle.Infrastructure.Persistence.Repositories;

public sealed class PantryItemRepository(AppDbContext dbContext) : IPantryItemRepository
{
    public Task<PantryItem?> GetAsync(Guid householdId, Guid pantryItemId, CancellationToken cancellationToken) =>
        dbContext.PantryItems.SingleOrDefaultAsync(i => i.HouseholdId == householdId && i.Id == pantryItemId, cancellationToken);

    public async Task<(IReadOnlyList<PantryItem> Items, int TotalCount)> GetPagedAsync(
        Guid householdId,
        bool lowStockOnly,
        int skip,
        int take,
        CancellationToken cancellationToken)
    {
        var query = dbContext.PantryItems.AsNoTracking().Where(i => i.HouseholdId == householdId);
        if (lowStockOnly)
        {
            // Mirrors PantryItem.IsLowStock, which is computed in memory and not mapped.
            query = query.Where(i => i.LowStockThreshold != null && i.Quantity <= i.LowStockThreshold);
        }

        var ordered = query.OrderBy(i => i.Name).ThenBy(i => i.Id);

        var totalCount = await ordered.CountAsync(cancellationToken);
        var items = await ordered.Skip(skip).Take(take).ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public void Add(PantryItem item) => dbContext.PantryItems.Add(item);

    public void Remove(PantryItem item) => dbContext.PantryItems.Remove(item);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);
}
