namespace LifePuzzle.Contracts.GroceryLists;

public sealed record GroceryListResponse(
    Guid Id,
    Guid HouseholdId,
    string Name,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
