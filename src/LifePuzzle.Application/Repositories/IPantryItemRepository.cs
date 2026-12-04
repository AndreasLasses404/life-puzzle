using LifePuzzle.Domain.Pantry;

namespace LifePuzzle.Application.Repositories;

public interface IPantryItemRepository
{
    /// <summary>Returns the tracked item only if it belongs to the household.</summary>
    Task<PantryItem?> GetAsync(Guid householdId, Guid pantryItemId, CancellationToken cancellationToken);

    /// <summary>By name. With <paramref name="lowStockOnly"/>, only items at or below their low stock threshold.</summary>
    Task<(IReadOnlyList<PantryItem> Items, int TotalCount)> GetPagedAsync(
        Guid householdId,
        bool lowStockOnly,
        int skip,
        int take,
        CancellationToken cancellationToken);

    void Add(PantryItem item);

    void Remove(PantryItem item);

    /// <summary>Throws <c>PersistenceConflictException</c> when the item changed since it was read.</summary>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
