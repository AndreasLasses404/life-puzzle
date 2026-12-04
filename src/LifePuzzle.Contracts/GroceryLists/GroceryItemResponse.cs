namespace LifePuzzle.Contracts.GroceryLists;

public sealed record GroceryItemResponse(
    Guid Id,
    Guid GroceryListId,
    string Name,
    string? Quantity,
    bool IsChecked,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
