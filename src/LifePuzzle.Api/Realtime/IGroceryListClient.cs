using LifePuzzle.Contracts.GroceryLists;

namespace LifePuzzle.Api.Realtime;

/// <summary>
/// The events <see cref="GroceryListHub"/> pushes to clients. Each method name is the event name the
/// client subscribes to (e.g. <c>connection.on("GroceryItemUpdated", item => ...)</c>).
/// Created/updated events carry the same body the REST endpoints return, so clients upsert by id.
/// </summary>
public interface IGroceryListClient
{
    Task GroceryListCreated(GroceryListResponse groceryList);

    Task GroceryListUpdated(GroceryListResponse groceryList);

    Task GroceryListDeleted(GroceryListDeletedEvent deleted);

    Task GroceryItemCreated(GroceryItemResponse item);

    Task GroceryItemUpdated(GroceryItemResponse item);

    Task GroceryItemDeleted(GroceryItemDeletedEvent deleted);
}
