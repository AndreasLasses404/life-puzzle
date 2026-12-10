using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.GroceryLists;
using Microsoft.EntityFrameworkCore;

namespace LifePuzzle.Infrastructure.Persistence.Repositories;

public sealed class GroceryCategoryRepository(AppDbContext dbContext) : IGroceryCategoryRepository
{
    public Task<GroceryCategory?> GetAsync(Guid groceryListId, Guid categoryId, CancellationToken cancellationToken) =>
        dbContext.GroceryCategories.SingleOrDefaultAsync(c => c.GroceryListId == groceryListId && c.Id == categoryId, cancellationToken);

    public async Task<IReadOnlyList<GroceryCategory>> GetByListAsync(Guid groceryListId, CancellationToken cancellationToken) =>
        await Ordered(dbContext.GroceryCategories, groceryListId).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<GroceryCategory>> GetByListReadOnlyAsync(Guid groceryListId, CancellationToken cancellationToken) =>
        await Ordered(dbContext.GroceryCategories.AsNoTracking(), groceryListId).ToListAsync(cancellationToken);

    public Task<bool> HasItemsAsync(Guid categoryId, CancellationToken cancellationToken) =>
        dbContext.GroceryItems.AnyAsync(i => i.CategoryId == categoryId, cancellationToken);

    public void Add(GroceryCategory category) => dbContext.GroceryCategories.Add(category);

    public void Remove(GroceryCategory category) => dbContext.GroceryCategories.Remove(category);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);

    private static IOrderedQueryable<GroceryCategory> Ordered(IQueryable<GroceryCategory> source, Guid groceryListId) =>
        source
            .Where(c => c.GroceryListId == groceryListId)
            .OrderBy(c => c.Position)
            .ThenBy(c => c.CreatedAtUtc)
            .ThenBy(c => c.Id);
}
