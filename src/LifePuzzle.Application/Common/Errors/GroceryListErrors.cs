using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Common.Errors;

public static class GroceryListErrors
{
    public static Error NotFound(Guid groceryListId) =>
        Error.NotFound("GroceryList.NotFound", $"No grocery list was found with id '{groceryListId}'.");

    public static Error ItemNotFound(Guid groceryItemId) =>
        Error.NotFound("GroceryItem.NotFound", $"No grocery item was found with id '{groceryItemId}'.");

    public static Error Full() =>
        Error.Conflict("GroceryList.Full", $"A grocery list can hold at most {GroceryList.MaxItems} items.");
}
