namespace LifePuzzle.Contracts.GroceryLists;

/// <summary>A list with all its items (bounded by the per-list item limit), oldest item first.</summary>
public sealed record GroceryListDetailResponse(
    Guid Id,
    Guid HouseholdId,
    string Name,
    Guid? ShopperMemberId,
    string Status,
    DateTimeOffset? CompletedAtUtc,
    Guid? CompletedByMemberId,
    IReadOnlyList<GroceryItemResponse> Items,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? UpdatedAtUtc);
