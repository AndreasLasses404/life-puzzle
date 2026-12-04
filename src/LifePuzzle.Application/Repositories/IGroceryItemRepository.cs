using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Repositories;

public interface IGroceryItemRepository
{
    /// <summary>Returns the tracked item only if it is on the list.</summary>
    Task<GroceryItem?> GetAsync(Guid groceryListId, Guid groceryItemId, CancellationToken cancellationToken);

    /// <summary>Oldest first.</summary>
    Task<(IReadOnlyList<GroceryItem> Items, int TotalCount)> GetPagedAsync(Guid groceryListId, int skip, int take, CancellationToken cancellationToken);

    /// <summary>All items on the list, oldest first, untracked.</summary>
    Task<IReadOnlyList<GroceryItem>> GetByListAsync(Guid groceryListId, CancellationToken cancellationToken);

    Task<int> CountAsync(Guid groceryListId, CancellationToken cancellationToken);

    /// <summary>The list's ticked items, tracked.</summary>
    Task<IReadOnlyList<GroceryItem>> GetCheckedAsync(Guid groceryListId, CancellationToken cancellationToken);

    /// <summary>The pantry items that items on the list already link to.</summary>
    Task<IReadOnlySet<Guid>> GetLinkedPantryItemIdsAsync(Guid groceryListId, CancellationToken cancellationToken);

    void Add(GroceryItem item);

    void Remove(GroceryItem item);

    void RemoveRange(IEnumerable<GroceryItem> items);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
