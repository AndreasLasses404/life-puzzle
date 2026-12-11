using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.GroceryLists;
using Microsoft.EntityFrameworkCore;

namespace LifePuzzle.Infrastructure.Persistence.Repositories;

public sealed class GroceryItemRepository(AppDbContext dbContext) : IGroceryItemRepository
{
    public Task<GroceryItem?> GetAsync(Guid groceryListId, Guid groceryItemId, CancellationToken cancellationToken) =>
        dbContext.GroceryItems.Include(i => i.Category).SingleOrDefaultAsync(i => i.GroceryListId == groceryListId && i.Id == groceryItemId, cancellationToken);

    public async Task<(IReadOnlyList<GroceryItem> Items, int TotalCount)> GetPagedAsync(Guid groceryListId, int skip, int take, CancellationToken cancellationToken)
    {
        var query = OrderedItems(groceryListId);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.Skip(skip).Take(take).ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<GroceryItem>> GetByListAsync(Guid groceryListId, CancellationToken cancellationToken) =>
        await OrderedItems(groceryListId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<GroceryItem>> GetGroupAsync(Guid groceryListId, Guid? categoryId, CancellationToken cancellationToken) =>
        await dbContext.GroceryItems
            .Include(i => i.Category)
            .Where(i => i.GroceryListId == groceryListId && i.CategoryId == categoryId)
            .OrderBy(i => i.Position)
            .ThenBy(i => i.CreatedAtUtc)
            .ThenBy(i => i.Id)
            .ToListAsync(cancellationToken);

    public async Task<int> GetNextPositionAsync(Guid groceryListId, Guid? categoryId, CancellationToken cancellationToken)
    {
        var highest = await dbContext.GroceryItems.AsNoTracking()
            .Where(i => i.GroceryListId == groceryListId && i.CategoryId == categoryId)
            .MaxAsync(i => (int?)i.Position, cancellationToken);

        return highest is null ? 0 : highest.Value + 1;
    }

    public Task<int> CountAsync(Guid groceryListId, CancellationToken cancellationToken) =>
        dbContext.GroceryItems.CountAsync(i => i.GroceryListId == groceryListId, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, GroceryItemCounts>> GetCountsAsync(
        IReadOnlyCollection<Guid> groceryListIds,
        CancellationToken cancellationToken)
    {
        if (groceryListIds.Count == 0)
        {
            return new Dictionary<Guid, GroceryItemCounts>();
        }

        return await dbContext.GroceryItems.AsNoTracking()
            .Where(i => groceryListIds.Contains(i.GroceryListId))
            .GroupBy(i => i.GroceryListId)
            .Select(g => new { ListId = g.Key, Total = g.Count(), Checked = g.Count(i => i.IsChecked) })
            .ToDictionaryAsync(c => c.ListId, c => new GroceryItemCounts(c.Total, c.Checked), cancellationToken);
    }

    public async Task<IReadOnlyList<GroceryItem>> GetCheckedAsync(Guid groceryListId, CancellationToken cancellationToken) =>
        await dbContext.GroceryItems
            .Where(i => i.GroceryListId == groceryListId && i.IsChecked)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlySet<Guid>> GetLinkedPantryItemIdsAsync(Guid groceryListId, CancellationToken cancellationToken)
    {
        var ids = await dbContext.GroceryItems.AsNoTracking()
            .Where(i => i.GroceryListId == groceryListId && i.PantryItemId != null)
            .Select(i => i.PantryItemId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken);

        return ids.ToHashSet();
    }

    public void Add(GroceryItem item) => dbContext.GroceryItems.Add(item);

    public void Remove(GroceryItem item) => dbContext.GroceryItems.Remove(item);

    public void RemoveRange(IEnumerable<GroceryItem> items) => dbContext.GroceryItems.RemoveRange(items);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);

    private IOrderedQueryable<GroceryItem> OrderedItems(Guid groceryListId) =>
        dbContext.GroceryItems.AsNoTracking()
            .Include(i => i.Category)
            .Where(i => i.GroceryListId == groceryListId)
            .OrderBy(i => i.Position)
            .ThenBy(i => i.CreatedAtUtc)
            .ThenBy(i => i.Id);
}
