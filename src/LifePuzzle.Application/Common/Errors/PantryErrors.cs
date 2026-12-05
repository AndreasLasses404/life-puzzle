namespace LifePuzzle.Application.Common.Errors;

public static class PantryErrors
{
    public static Error NotFound(Guid pantryItemId) =>
        Error.NotFound("PantryItem.NotFound", $"No pantry item was found with id '{pantryItemId}'.");

    public static Error ChangedConcurrently(Guid pantryItemId) =>
        Error.Conflict(
            "PantryItem.ChangedConcurrently",
            $"Pantry item '{pantryItemId}' was changed by someone else at the same time. Reload it and try again.");
}
