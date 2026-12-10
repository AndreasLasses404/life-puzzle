using LifePuzzle.Domain.GroceryLists;

namespace LifePuzzle.Application.Common.Errors;

public static class GroceryListErrors
{
    public static Error NotFound(Guid groceryListId) =>
        Error.NotFound("GroceryList.NotFound", $"No grocery list was found with id '{groceryListId}'.");

    public static Error ItemNotFound(Guid groceryItemId) =>
        Error.NotFound("GroceryItem.NotFound", $"No grocery item was found with id '{groceryItemId}'.");

    public static Error PantryItemNotFound(Guid pantryItemId) =>
        Error.Validation("GroceryItem.PantryItemNotFound", $"The household has no pantry item with id '{pantryItemId}'.");

    public static Error PantryQuantityWithoutPantryItem() =>
        Error.Validation("GroceryItem.PantryQuantityWithoutPantryItem", "A pantry quantity needs a pantry item to link to.");

    public static Error PutAwayConflict() =>
        Error.Conflict(
            "GroceryList.PutAwayConflict",
            "The list or a pantry item changed at the same time. Nothing was put away; reload and try again.");

    public static Error InvalidShopper(Guid memberId) =>
        Error.Validation("GroceryList.InvalidShopper", $"No member with id '{memberId}' belongs to this household.");

    public static Error Done() =>
        Error.Conflict("GroceryList.Done", "The grocery list is done and locked. Reopen it to change its items.");

    public static Error InvalidStatus(string? status) =>
        Error.Validation("GroceryList.InvalidStatus", $"A grocery list's status can only be Active or Done, not '{status}'.");

    public static Error Full() =>
        Error.Conflict("GroceryList.Full", $"A grocery list can hold at most {GroceryList.MaxItems} items.");
}
