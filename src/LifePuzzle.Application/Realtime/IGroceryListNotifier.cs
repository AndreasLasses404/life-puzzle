using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Application.Realtime;

/// <summary>
/// Tells everyone in a household that its grocery lists changed. Called after a change is saved;
/// implementations must not throw, since the change itself has already succeeded.
/// </summary>
/// <remarks>
/// No <see cref="CancellationToken"/>: once a change is saved, the other members must hear about it
/// even if the caller who made it has already disconnected.
/// </remarks>
public interface IGroceryListNotifier
{
    Task GroceryListCreatedAsync(GroceryListResponse groceryList);

    Task GroceryListUpdatedAsync(GroceryListResponse groceryList);

    Task GroceryListDeletedAsync(GroceryListDeletedEvent deleted);

    Task GroceryItemCreatedAsync(Guid householdId, GroceryItemResponse item);

    Task GroceryItemUpdatedAsync(Guid householdId, GroceryItemResponse item);

    Task GroceryItemDeletedAsync(GroceryItemDeletedEvent deleted);

    Task GroceryCategoryCreatedAsync(Guid householdId, GroceryCategoryResponse category);

    Task GroceryCategoryUpdatedAsync(Guid householdId, GroceryCategoryResponse category);

    Task GroceryCategoryDeletedAsync(GroceryCategoryDeletedEvent deleted);

    Task GroceryCategoriesReorderedAsync(GroceryCategoriesReorderedEvent reordered);

    Task GroceryItemsReorderedAsync(GroceryItemsReorderedEvent reordered);
}
