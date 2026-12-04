using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Repositories;

public interface IGroceryListRepository
{
    /// <summary>Returns the tracked list only if it belongs to the household.</summary>
    Task<GroceryList?> GetAsync(Guid householdId, Guid groceryListId, CancellationToken cancellationToken);

    /// <summary>Newest first.</summary>
    Task<(IReadOnlyList<GroceryList> Items, int TotalCount)> GetPagedAsync(Guid householdId, int skip, int take, CancellationToken cancellationToken);

    void Add(GroceryList groceryList);

    void Remove(GroceryList groceryList);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
