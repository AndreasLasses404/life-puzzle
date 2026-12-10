using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Repositories;

public interface IGroceryCategoryRepository
{
    /// <summary>Returns the tracked category only if it belongs to the list.</summary>
    Task<GroceryCategory?> GetAsync(Guid groceryListId, Guid categoryId, CancellationToken cancellationToken);

    /// <summary>The list's categories in stored order, tracked.</summary>
    Task<IReadOnlyList<GroceryCategory>> GetByListAsync(Guid groceryListId, CancellationToken cancellationToken);

    /// <summary>The list's categories in stored order, untracked.</summary>
    Task<IReadOnlyList<GroceryCategory>> GetByListReadOnlyAsync(Guid groceryListId, CancellationToken cancellationToken);

    /// <summary>Whether any item still uses the category.</summary>
    Task<bool> HasItemsAsync(Guid categoryId, CancellationToken cancellationToken);

    void Add(GroceryCategory category);

    void Remove(GroceryCategory category);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
