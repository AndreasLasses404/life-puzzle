using System.Linq.Expressions;
using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.Pantry;
using Microsoft.EntityFrameworkCore;

namespace LifePuzzle.Infrastructure.Persistence.Repositories;

public sealed class PantryItemRepository(AppDbContext dbContext) : IPantryItemRepository
{
    // Mirrors PantryItem.IsLowStock, which is computed in memory and not mapped.
    private static readonly Expression<Func<PantryItem, bool>> IsLowStock =
        i => i.LowStockThreshold != null && i.Quantity <= i.LowStockThreshold;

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
            query = query.Where(IsLowStock);
        }

        var ordered = query.OrderBy(i => i.Name).ThenBy(i => i.Id);

        var totalCount = await ordered.CountAsync(cancellationToken);
        var items = await ordered.Skip(skip).Take(take).ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task<bool> ExistsAsync(Guid householdId, Guid pantryItemId, CancellationToken cancellationToken) =>
        dbContext.PantryItems.AnyAsync(i => i.HouseholdId == householdId && i.Id == pantryItemId, cancellationToken);

    public async Task<IReadOnlyList<PantryItem>> GetLowStockAsync(Guid householdId, int take, CancellationToken cancellationToken) =>
        await dbContext.PantryItems.AsNoTracking()
            .Where(i => i.HouseholdId == householdId)
            .Where(IsLowStock)
            .OrderBy(i => i.Name)
            .ThenBy(i => i.Id)
            .Take(take)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PantryItem>> GetManyAsync(Guid householdId, IReadOnlyCollection<Guid> pantryItemIds, CancellationToken cancellationToken) =>
        pantryItemIds.Count == 0
            ? []
            : await dbContext.PantryItems
                .Where(i => i.HouseholdId == householdId && pantryItemIds.Contains(i.Id))
                .ToListAsync(cancellationToken);

    public void Add(PantryItem item) => dbContext.PantryItems.Add(item);

    public void Remove(PantryItem item) => dbContext.PantryItems.Remove(item);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);
}
