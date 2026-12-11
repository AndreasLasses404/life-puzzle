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

    public static Error CopySourceNotFound(Guid groceryListId) =>
        Error.Validation("GroceryList.CopySourceNotFound", $"The household has no grocery list with id '{groceryListId}' to copy from.");

    public static Error Full() =>
        Error.Conflict("GroceryList.Full", $"A grocery list can hold at most {GroceryList.MaxItems} items.");

    public static Error CategoryNotFound(Guid categoryId) =>
        Error.NotFound("GroceryCategory.NotFound", $"No grocery category was found with id '{categoryId}'.");

    public static Error InvalidCategoryName() =>
        Error.Validation(
            "GroceryCategory.InvalidName",
            $"A category name is required and cannot exceed {GroceryCategory.MaxNameLength} characters.");

    public static Error CategoryAlreadyExists(string name) =>
        Error.Conflict("GroceryCategory.AlreadyExists", $"The list already has a category named '{name}'.");

    public static Error CategoriesFull() =>
        Error.Conflict("GroceryCategory.Full", $"A grocery list can hold at most {GroceryCategory.MaxPerList} categories.");

    public static Error CategoryNotEmpty(Guid categoryId) =>
        Error.Conflict("GroceryCategory.NotEmpty", $"The category '{categoryId}' still has items; move or delete them first.");

    public static Error CategoryOrderMismatch() =>
        Error.Conflict(
            "GroceryCategory.OrderMismatch",
            "The category ids must be exactly the list's current categories, each once. Reload and try again.");

    public static Error CategoryConflict() =>
        Error.Conflict(
            "GroceryCategory.Conflict",
            "The list's categories changed at the same time. Nothing was saved; reload and try again.");
}
