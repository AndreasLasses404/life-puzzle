using LifePuzzle.Contracts.GroceryLists;
using LifePuzzle.Contracts.Pantry;

namespace LifePuzzle.Api.Realtime;

/// <summary>
/// The events <see cref="HouseholdHub"/> pushes to clients. Each method name is the event name the
/// client subscribes to (e.g. <c>connection.on("PantryItemUpdated", item => ...)</c>).
/// Created/updated events carry the same body the REST endpoints return, so clients upsert by id.
/// </summary>
public interface IHouseholdClient
{
    Task GroceryListCreated(GroceryListResponse groceryList);

    Task GroceryListUpdated(GroceryListResponse groceryList);

    Task GroceryListDeleted(GroceryListDeletedEvent deleted);

    Task GroceryItemCreated(GroceryItemResponse item);

    Task GroceryItemUpdated(GroceryItemResponse item);

    Task GroceryItemDeleted(GroceryItemDeletedEvent deleted);

    Task GroceryCategoryCreated(GroceryCategoryResponse category);

    /// <summary>A category was renamed: clients should update the category name of that list's items that carried the old name.</summary>
    Task GroceryCategoryUpdated(GroceryCategoryResponse category);

    Task GroceryCategoryDeleted(GroceryCategoryDeletedEvent deleted);

    Task GroceryCategoriesReordered(GroceryCategoriesReorderedEvent reordered);

    /// <summary>Items were moved: carries the full items of the affected categories in their new order.</summary>
    Task GroceryItemsReordered(GroceryItemsReorderedEvent reordered);

    Task PantryItemCreated(PantryItemResponse item);

    Task PantryItemUpdated(PantryItemResponse item);

    Task PantryItemDeleted(PantryItemDeletedEvent deleted);
}
