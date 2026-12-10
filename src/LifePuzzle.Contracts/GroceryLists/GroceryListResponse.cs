namespace LifePuzzle.Contracts.GroceryLists;

public sealed record GroceryListResponse(
    Guid Id,
    Guid HouseholdId,
    string Name,
    Guid? ShopperMemberId,
    string Status,
    DateTimeOffset? CompletedAtUtc,
    Guid? CompletedByMemberId,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
