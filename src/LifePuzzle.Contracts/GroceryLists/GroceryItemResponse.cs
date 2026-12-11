namespace LifePuzzle.Contracts.GroceryLists;

public sealed record GroceryItemResponse(
    Guid Id,
    Guid GroceryListId,
    string Name,
    string? Quantity,
    bool IsChecked,
    string? Category,
    int Position,
    Guid? PantryItemId,
    decimal? PantryQuantity,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
