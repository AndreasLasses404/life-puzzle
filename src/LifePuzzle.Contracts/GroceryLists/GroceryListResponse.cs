namespace LifePuzzle.Contracts.GroceryLists;

public sealed record GroceryListResponse(
    Guid Id,
    Guid HouseholdId,
    string Name,
    Guid? ShopperMemberId,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
