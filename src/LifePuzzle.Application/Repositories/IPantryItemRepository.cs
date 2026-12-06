using LifePuzzle.Domain.Pantry;

namespace LifePuzzle.Application.Repositories;

public interface IPantryItemRepository
{
    /// <summary>Returns the tracked item only if it belongs to the household.</summary>
    Task<PantryItem?> GetAsync(Guid householdId, Guid pantryItemId, CancellationToken cancellationToken);

    /// <summary>
    /// By name, or, with <see cref="PantryItemFilter.NeedsAttention"/>, expiring items first by best-before date and then
    /// the remaining low-stock items by name. Filtered in the database, so the total count matches the filter.
    /// </summary>
    Task<(IReadOnlyList<PantryItem> Items, int TotalCount)> GetPagedAsync(
        Guid householdId,
        PantryItemFilter filter,
        int skip,
        int take,
        CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid householdId, Guid pantryItemId, CancellationToken cancellationToken);

    /// <summary>Items at or below their low stock threshold, by name, at most <paramref name="take"/>, untracked.</summary>
    Task<IReadOnlyList<PantryItem>> GetLowStockAsync(Guid householdId, int take, CancellationToken cancellationToken);

    /// <summary>The household's tracked items among <paramref name="pantryItemIds"/>; ids from elsewhere are skipped.</summary>
    Task<IReadOnlyList<PantryItem>> GetManyAsync(Guid householdId, IReadOnlyCollection<Guid> pantryItemIds, CancellationToken cancellationToken);

    void Add(PantryItem item);

    void Remove(PantryItem item);

    /// <summary>Throws <c>PersistenceConflictException</c> when the item changed since it was read.</summary>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
