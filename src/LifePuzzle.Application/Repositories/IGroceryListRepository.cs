using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Repositories;

public interface IGroceryListRepository
{
    /// <summary>Returns the tracked list only if it belongs to the household.</summary>
    Task<GroceryList?> GetAsync(Guid householdId, Guid groceryListId, CancellationToken cancellationToken);

    /// <summary>Newest first; only lists with the given status, or all lists when it is null.</summary>
    Task<(IReadOnlyList<GroceryList> Items, int TotalCount)> GetPagedAsync(Guid householdId, GroceryListStatus? status, int skip, int take, CancellationToken cancellationToken);

    void Add(GroceryList groceryList);

    void Remove(GroceryList groceryList);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
