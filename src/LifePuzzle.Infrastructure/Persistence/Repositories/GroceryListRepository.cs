using LifePuzzle.Application.Repositories;
using LifePuzzle.Domain.GroceryLists;
using Microsoft.EntityFrameworkCore;

namespace LifePuzzle.Infrastructure.Persistence.Repositories;

public sealed class GroceryListRepository(AppDbContext dbContext) : IGroceryListRepository
{
    public Task<GroceryList?> GetAsync(Guid householdId, Guid groceryListId, CancellationToken cancellationToken) =>
        dbContext.GroceryLists.SingleOrDefaultAsync(l => l.HouseholdId == householdId && l.Id == groceryListId, cancellationToken);

    public async Task<(IReadOnlyList<GroceryList> Items, int TotalCount)> GetPagedAsync(Guid householdId, GroceryListStatus? status, int skip, int take, CancellationToken cancellationToken)
    {
        var lists = dbContext.GroceryLists.AsNoTracking().Where(l => l.HouseholdId == householdId);
        if (status is { } wanted)
        {
            lists = lists.Where(l => l.Status == wanted);
        }

        var query = lists
            .OrderByDescending(l => l.CreatedAtUtc)
            .ThenBy(l => l.Id);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.Skip(skip).Take(take).ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public void Add(GroceryList groceryList) => dbContext.GroceryLists.Add(groceryList);

    public void Remove(GroceryList groceryList) => dbContext.GroceryLists.Remove(groceryList);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);
}
