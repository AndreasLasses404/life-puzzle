using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Repositories;

public interface IGroceryItemRepository
{
    /// <summary>Returns the tracked item only if it is on the list.</summary>
    Task<GroceryItem?> GetAsync(Guid groceryListId, Guid groceryItemId, CancellationToken cancellationToken);

    /// <summary>Ordered by position, then oldest first, then id. Positions only order items within the same category.</summary>
    Task<(IReadOnlyList<GroceryItem> Items, int TotalCount)> GetPagedAsync(Guid groceryListId, int skip, int take, CancellationToken cancellationToken);

    /// <summary>All items on the list, ordered by position, then oldest first, then id, untracked.</summary>
    Task<IReadOnlyList<GroceryItem>> GetByListAsync(Guid groceryListId, CancellationToken cancellationToken);

    /// <summary>
    /// The tracked items of one (list, category) group in position order, with their categories loaded; a null
    /// category id is the uncategorised group.
    /// </summary>
    Task<IReadOnlyList<GroceryItem>> GetGroupAsync(Guid groceryListId, Guid? categoryId, CancellationToken cancellationToken);

    /// <summary>One more than the highest position in the (list, category) group, or 0 if the group is empty.</summary>
    Task<int> GetNextPositionAsync(Guid groceryListId, Guid? categoryId, CancellationToken cancellationToken);

    Task<int> CountAsync(Guid groceryListId, CancellationToken cancellationToken);

    /// <summary>Item counts per list in one query; a list without items is left out of the result.</summary>
    Task<IReadOnlyDictionary<Guid, GroceryItemCounts>> GetCountsAsync(IReadOnlyCollection<Guid> groceryListIds, CancellationToken cancellationToken);

    /// <summary>The list's ticked items, tracked.</summary>
    Task<IReadOnlyList<GroceryItem>> GetCheckedAsync(Guid groceryListId, CancellationToken cancellationToken);

    /// <summary>The pantry items that items on the list already link to.</summary>
    Task<IReadOnlySet<Guid>> GetLinkedPantryItemIdsAsync(Guid groceryListId, CancellationToken cancellationToken);

    void Add(GroceryItem item);

    void Remove(GroceryItem item);

    void RemoveRange(IEnumerable<GroceryItem> items);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
